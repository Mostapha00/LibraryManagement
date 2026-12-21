using LibraryManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Data;

public class AccountAccess(AuthenticationDbContext db, UserManager<ApplicationUser> users)
{
    public static bool Disabled(ApplicationUser u) => u.LockoutEnd == DateTimeOffset.MaxValue;

    public async Task<string?> Change(string id, string role, bool? enabled, string actor)
    {
        if (!AuthRoles.All.Contains(role)) return "Unknown role.";
        await using var tx = await db.Database.BeginTransactionAsync();
        var user = await users.FindByIdAsync(id);
        if (user == null) return "Account no longer exists.";
        var roles = await users.GetRolesAsync(user);
        var active = enabled ?? !Disabled(user);
        if (roles.Contains(AuthRoles.Admin) && (!active || role != AuthRoles.Admin)
            && !(await users.GetUsersInRoleAsync(AuthRoles.Admin)).Any(u => u.Id != id && !Disabled(u)))
            return "Keep at least one active administrator.";
        if (enabled.HasValue && active == Disabled(user))
        {
            user.LockoutEnabled = true;
            user.LockoutEnd = active ? null : DateTimeOffset.MaxValue;
            user.AccessFailedCount = 0;
        }
        if (roles.Count == 1 && roles.Contains(role) && enabled == null) return null;
        var remove = roles.Where(r => r != role).ToArray();
        if (remove.Length > 0 && !(await users.RemoveFromRolesAsync(user, remove)).Succeeded ||
            !roles.Contains(role) && !(await users.AddToRoleAsync(user, role)).Succeeded ||
            !(await users.UpdateSecurityStampAsync(user)).Succeeded)
            return "Account changed. Refresh and try again.";
        db.Audit.Add(new() { Actor = actor, Action = $"{user.Email} from {string.Join(",", roles)} to {role}, active={active}" });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return null;
    }
}
