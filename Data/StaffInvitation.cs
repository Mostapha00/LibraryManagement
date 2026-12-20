using System.Security.Cryptography;
using System.Text;

namespace LibraryManagement.Data;

public sealed class StaffInvitation
{
    private byte[]? _codeHash;

    public bool IsEnabled => _codeHash is not null;

    public async Task InitializeAsync(IWebHostEnvironment environment, IConfiguration configuration)
    {
        var code = configuration["Authentication:StaffInvitationCode"]?.Trim();
        if (string.IsNullOrEmpty(code) && environment.IsDevelopment())
        {
            var directory = Path.Combine(environment.ContentRootPath, "App_Data");
            Directory.CreateDirectory(directory);
            var codePath = Path.Combine(directory, "staff-invitation.txt");
            if (!File.Exists(codePath))
            {
                // Rename a complete file so simultaneous starts never read a partial code.
                var temporaryPath = Path.Combine(directory, $"staff-invitation.{Guid.NewGuid():N}.tmp");
                await File.WriteAllTextAsync(temporaryPath, Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
                try
                {
                    File.Move(temporaryPath, codePath);
                }
                catch (IOException) when (File.Exists(codePath))
                {
                    // Another process completed the same initialization.
                }
                finally
                {
                    File.Delete(temporaryPath);
                }
            }
            code = (await File.ReadAllTextAsync(codePath)).Trim();
        }

        if (string.IsNullOrEmpty(code))
        {
            _codeHash = null;
            return;
        }
        if (code.Length is < 32 or > 128)
            throw new InvalidOperationException("The staff invitation code must contain 32 to 128 characters.");

        _codeHash = SHA256.HashData(Encoding.UTF8.GetBytes(code));
    }

    public bool IsValid(string? code)
    {
        if (_codeHash is null || string.IsNullOrWhiteSpace(code) || code.Length > 128)
            return false;

        var submittedHash = SHA256.HashData(Encoding.UTF8.GetBytes(code.Trim()));
        return CryptographicOperations.FixedTimeEquals(_codeHash, submittedHash);
    }
}
