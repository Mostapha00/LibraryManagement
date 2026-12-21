using LibraryManagement.Models;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Data;

public record Pick(Book Book, string Reason);
public record Collection(string Name, IEnumerable<Pick> Picks);
public record Explore(List<Collection> Rows, List<Category> Categories);

public class Discovery(ApplicationDbContext db)
{
    public async Task<Explore> Browse(string user, string? mood)
    {
        var books = await db.Books.AsNoTracking().Include(b => b.Category).Include(b => b.Loans).ToListAsync();
        var saved = await db.Readings.AsNoTracking().Where(r => r.UserId == user).ToDictionaryAsync(r => r.BookId);
        var preference = await db.Goals.FindAsync(user, DateTime.Today.Year);
        var member = await db.ReaderMemberships.FindAsync(user);
        var ratings = await db.Readings.Where(r => r.Stars > 0).GroupBy(r => r.BookId)
            .Select(g => new { Id = g.Key, Average = g.Average(r => r.Stars) }).ToDictionaryAsync(x => x.Id, x => x.Average);
        var history = books.Where(b => b.Loans.Any(l => l.MemberId == member?.MemberId) ||
            saved.TryGetValue(b.Id, out var s) && (s.Favorite || s.Stars >= 4 || s.Progress > 0)).ToList();
        var tags = history.SelectMany(Tags).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var recent = DateTime.Today.AddDays(-30);
        int Trend(Book b) => b.Loans.Count(l => l.BorrowedOn >= recent);
        (Pick Choice, double Score) Rank(Book b)
        {
            var category = preference?.CategoryId == b.CategoryId;
            var author = history.Any(h => h.Author == b.Author);
            var genre = history.Any(h => h.CategoryId == b.CategoryId);
            var match = Tags(b).FirstOrDefault(tags.Contains);
            var stars = ratings.GetValueOrDefault(b.Id);
            var score = (category ? 8 : 0) + (author ? 6 : 0) + (genre ? 4 : 0) + (match != null ? 3 : 0)
                + stars / 2 + Math.Log(1 + b.Loans.Count);
            var reason = category ? "Your preferred category" : author ? "An author you?ve read or saved" :
                genre ? $"More {b.Category!.Name} from your interests" : match != null ? $"Shared theme ? {match}" :
                stars > 0 ? $"{stars:0.0} / 5 from readers" : b.Loans.Count > 0 ? $"{b.Loans.Count} previous loans" : $"Explore {b.Category!.Name}";
            return (new Pick(b, reason), score);
        }
        var rows = new List<Collection>();
        if (mood != null)
        {
            var category = mood switch { "Curious" => "Mystery", "Dreamy" => "Fantasy", "Bold" => "Adventure",
                "Reflective" => "Classics", _ => "Science fiction" };
            rows.Add(new(mood, books.Where(b => b.Category!.Name == category).Select(b => new Pick(b, category))));
        }
        rows.Add(new("Continue reading", books.Where(b => saved.GetValueOrDefault(b.Id)?.Progress is > 0 and < 100)
            .Select(b => new Pick(b, $"{saved[b.Id].Progress}% complete"))));
        rows.Add(new("Recommended for you", books.Except(history).Select(Rank).OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Choice.Book.Id).Take(8).Select(x => x.Choice)));
        rows.Add(new("Trending this month", books.Where(b => Trend(b) > 0).OrderByDescending(Trend).Take(8)
            .Select(b => new Pick(b, $"{Trend(b)} loans in 30 days"))));
        rows.Add(new("Recently added", books.OrderByDescending(b => b.Id).Take(8).Select(b => new Pick(b, b.Category!.Name))));
        return new(rows, books.GroupBy(b => b.CategoryId).OrderByDescending(g => g.Sum(b => b.Loans.Count))
            .Take(6).Select(g => g.First().Category!).ToList());
    }

    private static string[] Tags(Book book) => (book.Tags ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
}
