namespace LibraryManagement.Models;

public class BorrowBookViewModel
{
    public const int LoanPeriodDays = 14;

    public required Book Book { get; init; }
    public DateTime BorrowedOn { get; init; }
    public DateTime DueOn => BorrowedOn.AddDays(LoanPeriodDays);
    public bool AlreadyBorrowedByYou { get; init; }
}
