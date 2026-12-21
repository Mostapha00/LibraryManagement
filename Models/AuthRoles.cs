namespace LibraryManagement.Models;

public static class AuthRoles
{
    public const string Reader = "Reader";
    public const string Admin = "Admin";
    public static readonly string[] All = [Reader, Staff, Admin];
    public static bool AtDesk(this System.Security.Claims.ClaimsPrincipal user) =>
        user.IsInRole(Staff) || user.IsInRole(Admin);
    public const string Staff = "Staff";
}
