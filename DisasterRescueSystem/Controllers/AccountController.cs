using System.Security.Claims;
using DisasterRescueSystem.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace DisasterRescueSystem.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly UserManager<ApplicationUser> _users;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        SignInManager<ApplicationUser> signIn,
        UserManager<ApplicationUser> users,
        IConfiguration configuration,
        ILogger<AccountController> logger)
    {
        _signIn = signIn;
        _users = users;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null, string? error = null)
    {
        SetAuthViewData(returnUrl);
        if (error == "google") ModelState.AddModelError("", "Google sign-in was cancelled or could not be completed.");
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(string email, string password, bool rememberMe = false, string? returnUrl = null)
    {
        var user = await _users.FindByEmailAsync(email);
        if (user is not null)
        {
            var result = await _signIn.PasswordSignInAsync(user, password, rememberMe, lockoutOnFailure: true);
            if (result.Succeeded) return RedirectToLocal(returnUrl);
            if (result.IsLockedOut)
            {
                SetAuthViewData(returnUrl);
                ModelState.AddModelError("", "This account is locked. Please try again later.");
                return View();
            }
        }

        SetAuthViewData(returnUrl);
        ModelState.AddModelError("", "Invalid email or password.");
        return View();
    }

    [HttpGet]
    public IActionResult Register(string? returnUrl = null)
    {
        SetAuthViewData(returnUrl);
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model, string? returnUrl = null)
    {
        SetAuthViewData(returnUrl);
        if (!ModelState.IsValid) return View(model);

        var user = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            FullName = model.FullName
        };
        var createResult = await _users.CreateAsync(user, model.Password);
        if (!createResult.Succeeded)
        {
            AddIdentityErrors(createResult);
            return View(model);
        }

        var roleResult = await _users.AddToRoleAsync(user, "RescueTeam");
        if (!roleResult.Succeeded)
        {
            AddIdentityErrors(roleResult);
            var deleteResult = await _users.DeleteAsync(user);
            if (!deleteResult.Succeeded)
                _logger.LogError("Could not remove newly registered user {UserId} after role assignment failed.", user.Id);
            return View(model);
        }

        await _signIn.SignInAsync(user, isPersistent: false);
        return RedirectToLocal(returnUrl);
    }

    [HttpGet]
    public IActionResult GoogleLogin(string? returnUrl = null, bool isRegister = false)
    {
        if (!IsGoogleConfigured())
        {
            TempData["AuthError"] = "Google sign-in is not configured yet.";
            return RedirectToAction(isRegister ? nameof(Register) : nameof(Login), new { returnUrl });
        }

        var callbackUrl = Url.Action(nameof(GoogleCallback), "Account", new { returnUrl });
        var properties = _signIn.ConfigureExternalAuthenticationProperties("Google", callbackUrl!);
        return Challenge(properties, "Google");
    }

    [HttpGet]
    public async Task<IActionResult> GoogleCallback(string? returnUrl = null)
    {
        var info = await _signIn.GetExternalLoginInfoAsync();
        if (info is null)
        {
            TempData["AuthError"] = "Google sign-in could not be completed. Please try again.";
            return RedirectToAction(nameof(Login), new { returnUrl });
        }

        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

        var user = await _users.FindByLoginAsync(info.LoginProvider, info.ProviderKey);
        var createdNewUser = false;
        if (user is null)
        {
            var email = info.Principal.FindFirstValue(ClaimTypes.Email);
            var emailVerified = bool.TryParse(info.Principal.FindFirstValue("email_verified"), out var verified) && verified;
            if (string.IsNullOrWhiteSpace(email) || !emailVerified)
            {
                TempData["AuthError"] = "Google must provide a verified email address to continue.";
                return RedirectToAction(nameof(Login), new { returnUrl });
            }

            user = await _users.FindByEmailAsync(email);
            if (user is null)
            {
                var fullName = info.Principal.FindFirstValue(ClaimTypes.Name);
                user = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    FullName = string.IsNullOrWhiteSpace(fullName) ? email : fullName
                };

                var createResult = await _users.CreateAsync(user);
                if (!createResult.Succeeded)
                {
                    _logger.LogWarning("Google account creation failed: {Errors}", string.Join("; ", createResult.Errors.Select(error => error.Code)));
                    TempData["AuthError"] = "An account could not be created for this Google account.";
                    return RedirectToAction(nameof(Login), new { returnUrl });
                }
                createdNewUser = true;

                var roleResult = await _users.AddToRoleAsync(user, "RescueTeam");
                if (!roleResult.Succeeded)
                {
                    _logger.LogError("Could not assign RescueTeam role to Google user {UserId}: {Errors}",
                        user.Id, string.Join("; ", roleResult.Errors.Select(error => error.Code)));
                    await DeleteUnlinkedUserAsync(user);
                    TempData["AuthError"] = "An account could not be assigned the required role.";
                    return RedirectToAction(nameof(Login), new { returnUrl });
                }
            }
            else if (!user.EmailConfirmed)
            {
                user.EmailConfirmed = true;
                var updateResult = await _users.UpdateAsync(user);
                if (!updateResult.Succeeded)
                {
                    TempData["AuthError"] = "Your account could not be verified.";
                    return RedirectToAction(nameof(Login), new { returnUrl });
                }
            }

            var loginResult = await _users.AddLoginAsync(user, info);
            if (!loginResult.Succeeded)
            {
                _logger.LogWarning("Could not link Google login to user {UserId}: {Errors}",
                    user.Id, string.Join("; ", loginResult.Errors.Select(error => error.Code)));
                if (createdNewUser) await DeleteUnlinkedUserAsync(user);
                TempData["AuthError"] = "This Google account could not be linked to your account.";
                return RedirectToAction(nameof(Login), new { returnUrl });
            }
        }

        if (await _users.IsLockedOutAsync(user))
        {
            TempData["AuthError"] = "This account is locked. Please contact an administrator.";
            return RedirectToAction(nameof(Login), new { returnUrl });
        }

        await _signIn.SignInAsync(user, isPersistent: false);
        return RedirectToLocal(returnUrl);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    { await _signIn.SignOutAsync(); return RedirectToAction("Index", "Home"); }

    [HttpGet]
    public IActionResult AccessDenied() => View();

    private bool IsGoogleConfigured() =>
        !string.IsNullOrWhiteSpace(_configuration["Authentication:Google:ClientId"]) &&
        !string.IsNullOrWhiteSpace(_configuration["Authentication:Google:ClientSecret"]);

    private void SetAuthViewData(string? returnUrl)
    {
        ViewBag.ReturnUrl = returnUrl;
        ViewBag.GoogleConfigured = IsGoogleConfigured();
        if (TempData["AuthError"] is string error) ModelState.AddModelError("", error);
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
            ModelState.AddModelError("", error.Description);
    }

    private async Task DeleteUnlinkedUserAsync(ApplicationUser user)
    {
        var result = await _users.DeleteAsync(user);
        if (!result.Succeeded)
            _logger.LogError("Could not remove unlinked Google user {UserId}.", user.Id);
    }

    private IActionResult RedirectToLocal(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction("Index", "Home");
}
