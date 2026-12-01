using DisasterRescueSystem.Data;
using DisasterRescueSystem.Models;
using DisasterRescueSystem.Services;
using FirebaseAdmin;
using FirebaseAdmin.Auth;
using Google.Apis.Auth.OAuth2;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MongoDB.Bson;
using MongoDB.Driver;

var builder = WebApplication.CreateBuilder(args);

var firebaseProjectId = builder.Configuration["Firebase:ProjectId"];
var firebaseServiceAccountPath = builder.Configuration["Firebase:ServiceAccountPath"]
    ?? builder.Configuration["GOOGLE_APPLICATION_CREDENTIALS"];
FirebaseAuth? firebaseAdminAuth = null;
if (!string.IsNullOrWhiteSpace(firebaseServiceAccountPath))
{
    if (!File.Exists(firebaseServiceAccountPath))
        throw new InvalidOperationException("Firebase service-account file was not found at the configured path.");
    if (string.IsNullOrWhiteSpace(firebaseProjectId))
        throw new InvalidOperationException("Configure Firebase:ProjectId when Firebase service-account credentials are provided.");

    var firebaseApp = FirebaseApp.Create(new AppOptions
    {
        Credential = CredentialFactory.FromFile<ServiceAccountCredential>(firebaseServiceAccountPath).ToGoogleCredential(),
        ProjectId = firebaseProjectId
    }, "resqnet-disaster-system");
    firebaseAdminAuth = FirebaseAuth.GetAuth(firebaseApp);
}

var firebaseWeb = builder.Configuration.GetSection("Firebase:Web");
var firebaseWebConfig = new FirebaseWebConfig(
    firebaseWeb["ApiKey"] ?? string.Empty,
    firebaseWeb["AuthDomain"] ?? string.Empty,
    firebaseWeb["ProjectId"] ?? firebaseProjectId ?? string.Empty,
    firebaseWeb["StorageBucket"] ?? string.Empty,
    firebaseWeb["MessagingSenderId"] ?? string.Empty,
    firebaseWeb["AppId"] ?? string.Empty);
var firebaseWebConfigured = !string.IsNullOrWhiteSpace(firebaseWebConfig.ApiKey)
    && !string.IsNullOrWhiteSpace(firebaseWebConfig.AuthDomain)
    && !string.IsNullOrWhiteSpace(firebaseWebConfig.ProjectId)
    && !string.IsNullOrWhiteSpace(firebaseWebConfig.AppId);
builder.Services.AddSingleton(new FirebaseAuthConfiguration(
    firebaseAdminAuth,
    firebaseWebConfigured ? firebaseWebConfig : null));

var mongoConnectionString = builder.Configuration["MongoDB:ConnectionString"];
var mongoDatabaseName = builder.Configuration["MongoDB:DatabaseName"];
if (string.IsNullOrWhiteSpace(mongoConnectionString) || string.IsNullOrWhiteSpace(mongoDatabaseName))
    throw new InvalidOperationException("Configure MongoDB:ConnectionString and MongoDB:DatabaseName before starting the application.");

builder.Services.AddSingleton<IMongoClient>(_ => new MongoClient(mongoConnectionString));
builder.Services.AddSingleton<IMongoDatabase>(services =>
    services.GetRequiredService<IMongoClient>().GetDatabase(mongoDatabaseName));

var legacySqlConnectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (!string.IsNullOrWhiteSpace(legacySqlConnectionString))
{
    builder.Services.AddDbContext<LegacySqlDbContext>(options =>
        options.UseSqlServer(legacySqlConnectionString));
}
builder.Services.AddSingleton<MongoLegacyDataMigrator>();
builder.Services.AddSingleton<MongoOperationalStore>();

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

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

builder.Services.AddScoped<INearbyAgencyService, NearbyAgencyService>();
builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<EmailOtpService>();
builder.Services.AddControllersWithViews();
builder.Services.AddSignalR();

var app = builder.Build();

if (firebaseAdminAuth is null || !firebaseWebConfigured)
    app.Logger.LogWarning("Firebase sign-in is disabled. Configure the Firebase web settings and Firebase:ServiceAccountPath to enable it.");

var identityDatabase = app.Services.GetRequiredService<IMongoDatabase>();
await identityDatabase.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1));

var operationalStore = app.Services.GetRequiredService<MongoOperationalStore>();
if (!string.IsNullOrWhiteSpace(legacySqlConnectionString))
{
    using var migrationScope = app.Services.CreateScope();
    var legacyDatabase = migrationScope.ServiceProvider.GetRequiredService<LegacySqlDbContext>();
    await app.Services.GetRequiredService<MongoLegacyDataMigrator>()
        .MigrateAsync(legacyDatabase, operationalStore, app.Logger);
}
await operationalStore.InitializeAsync();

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

app.Run();
