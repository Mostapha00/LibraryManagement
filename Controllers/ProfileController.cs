using System.ComponentModel.DataAnnotations;
using LibraryManagement.Data;
using LibraryManagement.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Controllers;

[Authorize]
public class ProfileController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn,
    AuthenticationDbContext auth, ApplicationDbContext library) : Controller
{
    public async Task<IActionResult> Index()
    {
        var user = await users.GetUserAsync(User);
        return user == null ? Challenge() : View(new ProfileInput { FullName = user.FullName, Email = user.Email! });
    }

    [HttpPost, EnableRateLimiting("account")]
    public async Task<IActionResult> Index(ProfileInput input)
    {
        if (!ModelState.IsValid) return View(input);
        await using var tx = await auth.Database.BeginTransactionAsync();
        var u = await users.GetUserAsync(User);
        if (u == null) return Challenge();
        if (!await users.CheckPasswordAsync(u, input.CurrentPassword))
        {
            ModelState.AddModelError("", "Check your current password.");
            return View(input);
        }
        u.FullName = input.FullName.Trim();
        if (u.Email != input.Email.Trim()) u.EmailConfirmed = false;
        u.Email = u.UserName = input.Email.Trim();
        var result = input.NewPassword == null ? await users.UpdateSecurityStampAsync(u)
            : await users.ChangePasswordAsync(u, input.CurrentPassword, input.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors) ModelState.AddModelError("", error.Description);
            return View(input);
        }
        auth.Audit.Add(new() { Actor = User.Identity!.Name!, Action = $"Updated own profile ({u.Email})" });
        await auth.SaveChangesAsync();
        await library.Members.Where(m => library.ReaderMemberships.Any(r => r.UserId == u.Id && r.MemberId == m.Id))
            .ExecuteUpdateAsync(x => x.SetProperty(m => m.FullName, u.FullName).SetProperty(m => m.Email, u.Email));
        await tx.CommitAsync();
        await signIn.RefreshSignInAsync(u);
        TempData["Success"] = "Profile saved.";
        return RedirectToAction(nameof(Index));
    }
}

public class ProfileInput
{
    [Required, StringLength(100)] public string FullName { get; set; } = "";
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";
    [Required, StringLength(256)] public string CurrentPassword { get; set; } = "";
    [StringLength(256)] public string? NewPassword { get; set; }
    [Compare(nameof(NewPassword))] public string? ConfirmPassword { get; set; }
}
