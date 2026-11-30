using DisasterRescueSystem.Data;
using DisasterRescueSystem.Models;
using DisasterRescueSystem.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MongoDB.Bson;
using MongoDB.Driver;

var builder = WebApplication.CreateBuilder(args);

var mongoConnectionString = builder.Configuration["MongoDB:ConnectionString"];
var mongoDatabaseName = builder.Configuration["MongoDB:DatabaseName"];
if (string.IsNullOrWhiteSpace(mongoConnectionString) || string.IsNullOrWhiteSpace(mongoDatabaseName))
    throw new InvalidOperationException("Configure MongoDB:ConnectionString and MongoDB:DatabaseName before starting the application.");

builder.Services.AddSingleton<IMongoClient>(_ => new MongoClient(mongoConnectionString));
builder.Services.AddSingleton<IMongoDatabase>(services =>
    services.GetRequiredService<IMongoClient>().GetDatabase(mongoDatabaseName));

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 8;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.User.RequireUniqueEmail = true;
})
.AddUserStore<MongoUserStore>()
.AddRoleStore<MongoRoleStore>()
.AddDefaultTokenProviders();

var authentication = builder.Services.AddAuthentication();

var googleClientId = builder.Configuration["Authentication:Google:ClientId"];
var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];
if (!string.IsNullOrWhiteSpace(googleClientId) && !string.IsNullOrWhiteSpace(googleClientSecret))
{
    authentication.AddGoogle(options =>
    {
        options.ClientId = googleClientId;
        options.ClientSecret = googleClientSecret;
        options.SignInScheme = IdentityConstants.ExternalScheme;
        options.ClaimActions.MapJsonKey("email_verified", "verified_email");
        options.Events.OnRemoteFailure = context =>
        {
            context.Response.Redirect("/Account/Login?error=google");
            context.HandleResponse();
            return Task.CompletedTask;
        };
    });
}

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

builder.Services.AddScoped<INearbyAgencyService, NearbyAgencyService>();
builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
builder.Services.AddControllersWithViews();
builder.Services.AddSignalR();

var app = builder.Build();

var identityDatabase = app.Services.GetRequiredService<IMongoDatabase>();
await identityDatabase.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1));

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapHub<DisasterRescueSystem.Hubs.RescueHub>("/hubs/rescue");
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");

try
{
    using var scope = app.Services.CreateScope();
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    foreach (var role in new[] { "SuperAdmin", "RescueAgency", "EmergencyAuthority", "RescueTeam" })
    {
        if (await roleManager.RoleExistsAsync(role)) continue;
        var roleResult = await roleManager.CreateAsync(new ApplicationRole(role));
        if (!roleResult.Succeeded)
            throw new InvalidOperationException($"Could not create the {role} role: {string.Join("; ", roleResult.Errors.Select(error => error.Code))}");
    }

    var initialAdminEmail = app.Configuration["InitialAdmin:Email"];
    var initialAdminPassword = app.Configuration["InitialAdmin:Password"];
    if (!string.IsNullOrWhiteSpace(initialAdminEmail) && !string.IsNullOrWhiteSpace(initialAdminPassword))
    {
        if (await userManager.FindByEmailAsync(initialAdminEmail) is null)
        {
            var admin = new ApplicationUser
            {
                UserName = initialAdminEmail,
                Email = initialAdminEmail,
                FullName = app.Configuration["InitialAdmin:FullName"] ?? "System Administrator",
                EmailConfirmed = true
            };
            var createResult = await userManager.CreateAsync(admin, initialAdminPassword);
            if (!createResult.Succeeded)
            {
                app.Logger.LogError("Could not provision the configured initial administrator: {Errors}",
                    string.Join("; ", createResult.Errors.Select(error => error.Code)));
            }
            else
            {
                var roleResult = await userManager.AddToRoleAsync(admin, "SuperAdmin");
                if (!roleResult.Succeeded)
                {
                    app.Logger.LogError("Could not assign SuperAdmin to the configured initial administrator: {Errors}",
                        string.Join("; ", roleResult.Errors.Select(error => error.Code)));
                    var deleteResult = await userManager.DeleteAsync(admin);
                    if (!deleteResult.Succeeded)
                        app.Logger.LogError("Could not remove the unassigned initial administrator {UserId}.", admin.Id);
                }
            }
        }
    }
    else if (!string.IsNullOrWhiteSpace(initialAdminEmail) || !string.IsNullOrWhiteSpace(initialAdminPassword))
    {
        app.Logger.LogWarning("InitialAdmin:Email and InitialAdmin:Password must both be configured to provision an administrator.");
    }
}
catch (Exception ex)
{
    app.Logger.LogCritical(ex, "MongoDB account-store initialization failed.");
    throw;
}

try
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await db.Database.MigrateAsync();
    if (!await db.ResourceCategories.AnyAsync())
    {
        db.ResourceCategories.AddRange(
            new ResourceCategory { Name = "Ambulances" },
            new ResourceCategory { Name = "Rescue Vehicles" },
            new ResourceCategory { Name = "Boats" },
            new ResourceCategory { Name = "Medical Kits" },
            new ResourceCategory { Name = "Food Supplies" },
            new ResourceCategory { Name = "Drinking Water" },
            new ResourceCategory { Name = "Rescue Equipment" },
            new ResourceCategory { Name = "Medical Personnel" },
            new ResourceCategory { Name = "Volunteers" });
    }
    await db.SaveChangesAsync();
}
catch (Exception ex)
{
    app.Logger.LogWarning(ex, "SQL Server is not available. Configure DefaultConnection before database operations.");
}

app.Run();
