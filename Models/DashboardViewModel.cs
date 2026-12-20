namespace LibraryManagement.Models;

public class DashboardViewModel
{
    public int BookCount { get; set; }
    public int CategoryCount { get; set; }
    public int MemberCount { get; set; }
    public int ActiveLoanCount { get; set; }
    public int OverdueLoanCount { get; set; }
    public List<BookSummary> Books { get; set; } = new();
    public List<RecentLoan> RecentLoans { get; set; } = new();
}

public class BookSummary
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public bool IsAvailable { get; set; }
    public string Description { get; set; } = string.Empty;
    public int? PublishedYear { get; set; }
    public string? CoverImagePath { get; set; }
}

public class RecentLoan
{
    public int Id { get; set; }
    public string BookTitle { get; set; } = string.Empty;
    public string MemberName { get; set; } = string.Empty;
    public DateTime BorrowedOn { get; set; }
    public DateTime DueOn { get; set; }
    public DateTime? ReturnedOn { get; set; }
    public bool IsOverdue { get; set; }
}
