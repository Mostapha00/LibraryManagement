using LibraryManagement.Data;
using LibraryManagement.Models;
using LibraryManagement.Models.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Controllers;

[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
[RequestSizeLimit(16_384)]
public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly AuthenticationDbContext _context;
    private readonly StaffInvitation _invitation;

    public AccountController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn,
        AuthenticationDbContext context, StaffInvitation invitation)
    {
        _users = users;
        _signIn = signIn;
        _context = context;
        _invitation = invitation;
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        return View(new LoginViewModel { ReturnUrl = SafeReturnUrl(returnUrl) });
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("account")]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        model.ReturnUrl = SafeReturnUrl(model.ReturnUrl);
        if (ModelState.IsValid)
        {
            var result = await _signIn.PasswordSignInAsync(model.Email, model.Password,
                model.RememberMe, lockoutOnFailure: true);
            if (result.Succeeded)
                return LocalRedirect(model.ReturnUrl ?? Url.Action("Index", "Home")!);

            // The same response covers unknown accounts, incorrect passwords, and lockouts.
            ModelState.AddModelError(string.Empty,
                "Unable to sign in. Check your email and password, or try again later.");
        }

        model.Password = string.Empty;
        ClearSecretValue(nameof(model.Password));
        return View(model);
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Register(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        return View(new RegisterViewModel { ReturnUrl = SafeReturnUrl(returnUrl) });
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("account")]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        model.ReturnUrl = SafeReturnUrl(model.ReturnUrl);
        var staffRequested = !string.IsNullOrWhiteSpace(model.StaffInvitationCode);
        if (staffRequested && !_invitation.IsValid(model.StaffInvitationCode))
            ModelState.AddModelError(nameof(model.StaffInvitationCode), "The staff invitation code is invalid.");

        if (ModelState.IsValid)
        {
            var user = new ApplicationUser
            {
                FullName = model.FullName,
                UserName = model.Email,
                Email = model.Email,
                LockoutEnabled = true,
            };

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var created = await _users.CreateAsync(user, model.Password);
                if (created.Succeeded)
                {
                    var assigned = await _users.AddToRoleAsync(user, staffRequested ? AuthRoles.Staff : AuthRoles.Reader);
                    if (!assigned.Succeeded)
                        throw new InvalidOperationException("The account role could not be assigned.");
                    await transaction.CommitAsync();
                    await _signIn.SignInAsync(user, isPersistent: false);
                    return LocalRedirect(model.ReturnUrl ?? Url.Action("Index", "Home")!);
                }

                AddRegistrationErrors(created);
                await transaction.RollbackAsync();
            }
            catch (DbUpdateException error) when (DatabaseErrors.IsUniqueViolation(error))
            {
                await transaction.RollbackAsync();
                ModelState.AddModelError(nameof(model.Email), "An account with this email already exists. Sign in instead.");
            }
        }

        // Password values and invitation codes never return in rendered HTML.
        model.Password = string.Empty;
        model.ConfirmPassword = string.Empty;
        model.StaffInvitationCode = null;
        ClearSecretValue(nameof(model.Password));
        ClearSecretValue(nameof(model.ConfirmPassword));
        ClearSecretValue(nameof(model.StaffInvitationCode));
        return View(model);
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signIn.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [Authorize, HttpGet]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    private string? SafeReturnUrl(string? returnUrl) =>
        returnUrl is { Length: <= 2048 } && Url.IsLocalUrl(returnUrl) ? returnUrl : null;

    private void AddRegistrationErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            if (error.Code is "DuplicateEmail" or "DuplicateUserName")
            {
                if (ModelState[nameof(RegisterViewModel.Email)]?.Errors.Any() != true)
                    ModelState.AddModelError(nameof(RegisterViewModel.Email),
                        "An account with this email already exists. Sign in instead.");
            }
            else
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
        }
    }

    private void ClearSecretValue(string field)
    {
        if (!ModelState.TryGetValue(field, out var entry)) return;
        var messages = entry.Errors.Select(error => error.ErrorMessage).Where(message => message.Length > 0).ToArray();
        ModelState.Remove(field);
        foreach (var message in messages) ModelState.AddModelError(field, message);
    }
}
