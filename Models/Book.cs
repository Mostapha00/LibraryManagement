using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace LibraryManagement.Models;

// One book record represents one physical copy in this first version.
public class Book
{
    public int Id { get; set; }

    [Required, StringLength(150)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string Author { get; set; } = string.Empty;

    [Required, StringLength(1500)]
    public string Description { get; set; } = string.Empty;

    [StringLength(20), Display(Name = "ISBN")]
    public string? Isbn { get; set; }

    [Range(1, 2100), Display(Name = "Publication year")]
    public int? PublishedYear { get; set; }

    [Required, StringLength(40)]
    public string Language { get; set; } = "English";

    [StringLength(200), Display(Name = "Themes")]
    public string? Tags { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Choose a category."), Display(Name = "Category")]
    public int CategoryId { get; set; }

    // Web path of an uploaded cover photo, e.g. /images/books/3f2c....jpg. Set only by the
    // controller after the upload has been checked, never bound from the form.
    [StringLength(260), ValidateNever, Display(Name = "Cover photo")]
    public string? CoverImagePath { get; set; }

    [ValidateNever]
    public Category? Category { get; set; }

    [ValidateNever]
    public ICollection<Loan> Loans { get; set; } = new List<Loan>();

    // Controllers load Loans before displaying availability.
    [NotMapped, ValidateNever]
    public bool IsAvailable => !Loans.Any(loan => loan.ReturnedOn == null);
}
