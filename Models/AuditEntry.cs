namespace LibraryManagement.Models;

public class AuditEntry
{
    public int Id { get; set; }
    public DateTime AtUtc { get; set; } = DateTime.UtcNow;
    public required string Actor { get; set; }
    public required string Action { get; set; }
}
