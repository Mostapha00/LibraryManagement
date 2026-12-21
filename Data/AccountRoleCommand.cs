using LibraryManagement.Models;
using Microsoft.AspNetCore.Identity;

namespace LibraryManagement.Data;

/// <summary>
/// Command-line role changes. Sign-up always creates a reader account; the library owner
/// runs <c>make-staff &lt;email&gt;</c> to give that account staff access, or
/// <c>make-reader &lt;email&gt;</c> to take it away again.
/// </summary>
public sealed record AccountRoleCommand(string Role, string? Email, string[] AppArgs)
{
    public const string Usage = "Usage: make-staff <email>   or   make-reader <email>";

    /// <summary>Returns the command when the arguments start with one, otherwise null.</summary>
    public static AccountRoleCommand? Parse(string[] args)
    {
        if (args.Length == 0) return null;
        var role = args[0].ToLowerInvariant() switch
        {
            "make-staff" => AuthRoles.Staff,
            "make-reader" => AuthRoles.Reader,
            _ => null,
        };
        if (role is null) return null;

        var email = args.Length > 1 && !args[1].StartsWith('-') ? args[1].Trim() : null;
        return new AccountRoleCommand(role, email, args.Skip(email is null ? 1 : 2).ToArray());
    }

    public async Task<int> RunAsync(IServiceProvider services)
    {
        if (string.IsNullOrEmpty(Email))
        {
            Console.Error.WriteLine(Usage);
            return 2;
        }

        using var scope = services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(Email);
        if (user is null)
        {
            Console.Error.WriteLine($"No account uses {Email}. Sign up with that email first, then run this again.");
            return 1;
        }

        var otherRole = Role == AuthRoles.Staff ? AuthRoles.Reader : AuthRoles.Staff;
        var roles = await users.GetRolesAsync(user);
        if (roles.Contains(Role) && !roles.Contains(otherRole))
        {
            Console.WriteLine($"{user.Email} is already a {Role.ToLowerInvariant()} account. Nothing changed.");
            return 0;
        }

        var context = scope.ServiceProvider.GetRequiredService<AuthenticationDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync();
        if (!roles.Contains(Role)) Check(await users.AddToRoleAsync(user, Role));
        if (roles.Contains(otherRole)) Check(await users.RemoveFromRoleAsync(user, otherRole));
        // A new security stamp makes open sessions pick up the new role at their next check.
        Check(await users.UpdateSecurityStampAsync(user));
        await transaction.CommitAsync();

        Console.WriteLine($"{user.Email} is now a {Role.ToLowerInvariant()} account. " +
            "If they are logged in, they should log out and log in again.");
        return 0;
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException("The account role could not be changed: " +
                string.Join(" ", result.Errors.Select(error => error.Description)));
    }
}
