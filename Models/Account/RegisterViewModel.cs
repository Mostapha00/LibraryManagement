using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace LibraryManagement.Models.Account;

public class RegisterViewModel
{
    private string _fullName = string.Empty;
    private string _email = string.Empty;

    [Required, StringLength(100), Display(Name = "Full name")]
    public string FullName
    {
        get => _fullName;
        set => _fullName = value?.Trim() ?? string.Empty;
    }

    [Required, EmailAddress, StringLength(256)]
    public string Email
    {
        get => _email;
        set => _email = value?.Trim() ?? string.Empty;
    }

    [Required, StringLength(128, MinimumLength = 10), DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required, DataType(DataType.Password), Compare(nameof(Password), ErrorMessage = "The passwords do not match.")]
    [Display(Name = "Confirm password")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [StringLength(128), DataType(DataType.Password), Display(Name = "Staff invitation code")]
    public string? StaffInvitationCode { get; set; }

    [ValidateNever]
    public string? ReturnUrl { get; set; }
}
