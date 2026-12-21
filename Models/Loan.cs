using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace LibraryManagement.Models;

public class Loan : IValidatableObject
{
    public bool RenewalRequested { get; set; }
    public bool Renewed { get; set; }
    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Choose a book."), Display(Name = "Book")]
    public int BookId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Choose a member."), Display(Name = "Member")]
    public int MemberId { get; set; }

    [BindRequired, Required, DataType(DataType.Date), Display(Name = "Borrowed on")]
    public DateTime BorrowedOn { get; set; } = DateTime.Today;

    [BindRequired, Required, DataType(DataType.Date), Display(Name = "Due on")]
    public DateTime DueOn { get; set; } = DateTime.Today.AddDays(14);

    [DataType(DataType.Date), Display(Name = "Returned on")]
    public DateTime? ReturnedOn { get; set; }

    [ValidateNever]
    public Book? Book { get; set; }

    [ValidateNever]
    public Member? Member { get; set; }

    [NotMapped, ValidateNever]
    public bool IsOverdue => ReturnedOn == null && DueOn.Date < DateTime.Today;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (BorrowedOn == default || BorrowedOn.Date > DateTime.Today)
            yield return new ValidationResult("Choose a borrowing date on or before today.", new[] { nameof(BorrowedOn) });
        if (DueOn == default || DueOn.Date < BorrowedOn.Date)
            yield return new ValidationResult("The due date must be on or after the borrowing date.", new[] { nameof(DueOn) });
        if (ReturnedOn.HasValue && (ReturnedOn.Value.Date < BorrowedOn.Date || ReturnedOn.Value.Date > DateTime.Today))
            yield return new ValidationResult("The return date must be between the borrowing date and today.", new[] { nameof(ReturnedOn) });
    }
}
