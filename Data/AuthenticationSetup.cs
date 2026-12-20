using LibraryManagement.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Data;

public static class AuthenticationSetup
{
    public static async Task InitializeAsync(IServiceProvider services, IWebHostEnvironment environment,
        IConfiguration configuration)
    {
        Directory.CreateDirectory(Path.Combine(environment.ContentRootPath, "App_Data"));
        using var scope = services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AuthenticationDbContext>();
        await context.Database.MigrateAsync();

        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { AuthRoles.Reader, AuthRoles.Staff })
        {
            if (await roles.RoleExistsAsync(role)) continue;
            var result = await roles.CreateAsync(new IdentityRole(role));
            if (!result.Succeeded)
                throw new InvalidOperationException($"Could not initialize the {role} role: " +
                    string.Join(" ", result.Errors.Select(error => error.Description)));
        }

        await services.GetRequiredService<StaffInvitation>().InitializeAsync(environment, configuration);
    }
}
