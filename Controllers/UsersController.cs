using LibraryManagement.Data;
using LibraryManagement.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Controllers;

[Authorize(Policy = "Administration")]
public class UsersController(AuthenticationDbContext db, AccountAccess access) : Controller
{
    public async Task<IActionResult> Index()
    {
        ViewBag.Audit = await db.Audit.OrderByDescending(x => x.Id).Take(100).ToListAsync();
        return View(await (from u in db.Users join ur in db.UserRoles on u.Id equals ur.UserId
                           join r in db.Roles on ur.RoleId equals r.Id orderby u.FullName
                           select new AccountRow(u.Id, u.FullName, u.Email!, r.Name!, u.LockoutEnd)).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> Change(string id, string role, bool? enabled)
    {
        if (!ModelState.IsValid || enabled == null) return BadRequest();
        var error = await access.Change(id, role, enabled, User.Identity!.Name!);
        TempData[error == null ? "Success" : "Error"] = error ?? "Account updated.";
        return RedirectToAction(nameof(Index));
    }
}

public record AccountRow(string Id, string Name, string Email, string Role, DateTimeOffset? LockoutEnd);
