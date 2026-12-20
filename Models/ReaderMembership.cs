using System.ComponentModel.DataAnnotations;

namespace LibraryManagement.Models;

// Account IDs, never email addresses, determine which borrower record a reader owns.
// Accounts live in a separate database, so UserId has no cross-database foreign key.
public class ReaderMembership
{
    [Key, StringLength(450)]
    public string UserId { get; set; } = string.Empty;

    public int MemberId { get; set; }

    public Member Member { get; set; } = null!;
}
