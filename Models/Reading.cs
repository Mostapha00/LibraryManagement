using System.ComponentModel.DataAnnotations;

namespace LibraryManagement.Models;

public class Hold
{
    public int Id { get; set; }
    public required string UserId { get; set; }
    public int BookId { get; set; }
    public Book Book { get; set; } = null!;
    public DateTime? UntilUtc { get; set; }
}

public class Notice
{
    public int Id { get; set; }
    public required string UserId { get; set; }
    public required string Message { get; set; }
    public string? EventKey { get; set; }
    public bool Seen { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
}

public class Reading
{
    public required string UserId { get; set; }
    public int BookId { get; set; }
    public Book Book { get; set; } = null!;
    public int Progress { get; set; }
    public bool Favorite { get; set; }
    public int Stars { get; set; }
    [StringLength(800)] public string? Review { get; set; }
    public DateTime? Finished { get; set; }
}

public class ReadingGoal
{
    public required string UserId { get; set; }
    public int Year { get; set; }
    public int Target { get; set; }
    public int? CategoryId { get; set; }
}

public class LibraryOptions
{
    public int Id { get; set; }
    public int PickupHours { get; set; } = 48;
    public int RenewalDays { get; set; } = 7;
}
