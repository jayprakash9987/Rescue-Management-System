using System.Text.Json;
using DisasterRescueSystem.Models;
using DisasterRescueSystem.Services;
using FirebaseAdmin.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Driver;

namespace DisasterRescueSystem.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AccountController> _logger;
    private readonly FirebaseAuthConfiguration _firebase;
    private readonly IMongoCollection<ApplicationUser> _mongoUsers;

    public AccountController(
        SignInManager<ApplicationUser> signIn,
        UserManager<ApplicationUser> users,
        IConfiguration configuration,
        ILogger<AccountController> logger,
        FirebaseAuthConfiguration firebase,
        IMongoDatabase database)
    {
        _signIn = signIn;
        _users = users;
        _configuration = configuration;
        _logger = logger;
        _firebase = firebase;
        _mongoUsers = database.GetCollection<ApplicationUser>("AspNetUsers");
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        SetAuthViewData(returnUrl);
        return View();
    }

    [HttpGet]
    public IActionResult Register(string? returnUrl = null)
    {
        SetAuthViewData(returnUrl);
        return View();
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> FirebaseLogin([FromBody] FirebaseLoginRequest request)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.IdToken))
            return BadRequest(new { message = "A Firebase ID token is required." });
        if (!_firebase.IsEnabled)
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Firebase sign-in is not configured on this server." });

        FirebaseToken token;
        try
        {
            token = await _firebase.AdminAuth!.VerifyIdTokenAsync(request.IdToken, checkRevoked: true);
        }
        catch (FirebaseAuthException ex)
        {
            _logger.LogWarning(ex, "Firebase rejected a sign-in token.");
            return Unauthorized(new { message = "Firebase sign-in could not be verified. Please try again." });
        }

        var email = ReadFirebaseClaim(token, "email");
        var emailVerified = token.Claims.TryGetValue("email_verified", out var verifiedClaim)
            && bool.TryParse(verifiedClaim?.ToString(), out var verified)
            && verified;
        if (!emailVerified || string.IsNullOrWhiteSpace(email))
            return Unauthorized(new { message = "Use a Firebase account with a verified email address." });

        var user = await _mongoUsers.Find(item => item.FirebaseUid == token.Uid).FirstOrDefaultAsync();
        user ??= await _users.FindByEmailAsync(email);
        if (user is not null && !string.IsNullOrWhiteSpace(user.FirebaseUid)
            && !string.Equals(user.FirebaseUid, token.Uid, StringComparison.Ordinal))
            return Conflict(new { message = "This email address is linked to a different Firebase account." });

        var createdNewUser = false;
        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = ReadFirebaseClaim(token, "name") ?? email,
                FirebaseUid = token.Uid
            };
            var createResult = await _users.CreateAsync(user);
            if (!createResult.Succeeded)
            {
                _logger.LogWarning("Firebase account synchronization failed: {Errors}",
                    string.Join("; ", createResult.Errors.Select(error => error.Code)));
                return Conflict(new { message = "A RESQNET account could not be created for this Firebase user." });
            }
            createdNewUser = true;

            var roleResult = await _users.AddToRoleAsync(user, "RescueTeam");
            if (!roleResult.Succeeded)
            {
                _logger.LogError("Could not assign RescueTeam to Firebase user {UserId}: {Errors}",
                    user.Id, string.Join("; ", roleResult.Errors.Select(error => error.Code)));
                await DeleteUnlinkedUserAsync(user);
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "The Firebase account could not be assigned an application role." });
            }
        }
        else
        {
            if (await _users.IsLockedOutAsync(user))
                return StatusCode(StatusCodes.Status403Forbidden,
                    new { message = "This account is locked. Please contact an administrator." });

            var changed = false;
            if (string.IsNullOrWhiteSpace(user.FirebaseUid))
            {
                user.FirebaseUid = token.Uid;
                changed = true;
            }
            if (!user.EmailConfirmed)
            {
                user.EmailConfirmed = true;
                changed = true;
            }
            if (string.IsNullOrWhiteSpace(user.FullName))
            {
                user.FullName = ReadFirebaseClaim(token, "name") ?? email;
                changed = true;
            }
            if (changed)
            {
                var updateResult = await _users.UpdateAsync(user);
                if (!updateResult.Succeeded)
                {
                    _logger.LogWarning("Could not link Firebase user {UserId}: {Errors}",
                        user.Id, string.Join("; ", updateResult.Errors.Select(error => error.Code)));
                    return Conflict(new { message = "The Firebase account could not be linked to this RESQNET account." });
                }
            }
        }

        var configuredAdminEmail = _configuration["Firebase:AdminEmail"];
        if (!string.IsNullOrWhiteSpace(configuredAdminEmail)
            && string.Equals(email, configuredAdminEmail.Trim(), StringComparison.OrdinalIgnoreCase)
            && !await _users.IsInRoleAsync(user, "SuperAdmin"))
        {
            var adminRoleResult = await _users.AddToRoleAsync(user, "SuperAdmin");
            if (!adminRoleResult.Succeeded)
            {
                _logger.LogError("Could not grant SuperAdmin to configured Firebase admin {UserId}: {Errors}",
                    user.Id, string.Join("; ", adminRoleResult.Errors.Select(error => error.Code)));
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new { message = "The account could not be assigned the administrator role." });
            }
        }

        if (createdNewUser && await _users.IsLockedOutAsync(user))
            return StatusCode(StatusCodes.Status403Forbidden,
                new { message = "This account is locked. Please contact an administrator." });

        await _signIn.SignInAsync(user, isPersistent: false);
        var redirectUrl = Url.IsLocalUrl(request.ReturnUrl)
            ? request.ReturnUrl!
            : Url.Action("Index", "Home")!;
        return Ok(new { redirectUrl });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    { await _signIn.SignOutAsync(); return RedirectToAction("Index", "Home"); }

    [HttpGet]
    public IActionResult AccessDenied() => View();

    private void SetAuthViewData(string? returnUrl)
    {
        ViewBag.ReturnUrl = returnUrl;
        ViewBag.FirebaseConfigured = _firebase.IsEnabled;
        ViewBag.FirebaseWebConfigJson = JsonSerializer.Serialize(
            _firebase.WebConfig,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (TempData["AuthError"] is string error) ModelState.AddModelError("", error);
    }

    private static string? ReadFirebaseClaim(FirebaseToken token, string claimName) =>
        token.Claims.TryGetValue(claimName, out var value) ? value?.ToString() : null;

    public sealed record FirebaseLoginRequest(string IdToken, string? ReturnUrl);

    private async Task DeleteUnlinkedUserAsync(ApplicationUser user)
    {
        var result = await _users.DeleteAsync(user);
        if (!result.Succeeded)
            _logger.LogError("Could not remove unlinked Firebase user {UserId}.", user.Id);
    }
}
