using Microsoft.EntityFrameworkCore;
using LibraryManagement.Models;
using System.Text.Json;

namespace LibraryManagement.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    protected ApplicationDbContext(DbContextOptions options) : base(options) { }
    public DbSet<Hold> Holds => Set<Hold>();
    public DbSet<Notice> Notices => Set<Notice>();
    public DbSet<Reading> Readings => Set<Reading>();
    public DbSet<ReadingGoal> Goals => Set<ReadingGoal>();
    public DbSet<LibraryOptions> Settings => Set<LibraryOptions>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Book> Books => Set<Book>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Loan> Loans => Set<Loan>();
    public DbSet<ReaderMembership> ReaderMemberships => Set<ReaderMembership>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Hold>().HasIndex(h => new { h.BookId, h.UserId }).IsUnique();
        modelBuilder.Entity<Hold>().HasOne(h => h.Book).WithMany().OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Notice>().HasIndex(n => new { n.UserId, n.EventKey }).IsUnique().HasFilter("[EventKey] IS NOT NULL");
        modelBuilder.Entity<Reading>().HasKey(r => new { r.UserId, r.BookId });
        modelBuilder.Entity<ReadingGoal>().HasKey(g => new { g.UserId, g.Year });
        modelBuilder.Entity<Category>().HasIndex(c => c.Name).IsUnique();
        modelBuilder.Entity<ReaderMembership>().HasIndex(m => m.MemberId).IsUnique();
        modelBuilder.Entity<ReaderMembership>()
            .HasOne(m => m.Member).WithOne()
            .HasForeignKey<ReaderMembership>(m => m.MemberId).OnDelete(DeleteBehavior.Cascade);
        // This database rule also rejects two borrowing requests that arrive together.
        modelBuilder.Entity<Loan>().HasIndex(l => l.BookId).IsUnique()
            .HasFilter("[ReturnedOn] IS NULL");
        modelBuilder.Entity<Book>()
            .HasOne(b => b.Category).WithMany(c => c.Books)
            .HasForeignKey(b => b.CategoryId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Loan>()
            .HasOne(l => l.Book).WithMany(b => b.Loans)
            .HasForeignKey(l => l.BookId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Loan>()
            .HasOne(l => l.Member).WithMany(m => m.Loans)
            .HasForeignKey(l => l.MemberId).OnDelete(DeleteBehavior.Restrict);

        // Fixed IDs make the JSON sample data repeatable in EF migrations.
        var jsonPath = Path.Combine(AppContext.BaseDirectory, "Data", "seed-data.json");
        var seed = JsonSerializer.Deserialize<SeedData>(File.ReadAllText(jsonPath))
            ?? throw new InvalidOperationException("The sample data file is empty.");
        modelBuilder.Entity<Category>().HasData(seed.Categories);
        modelBuilder.Entity<Book>().HasData(seed.Books);
        modelBuilder.Entity<Member>().HasData(seed.Members);
        modelBuilder.Entity<Loan>().HasData(seed.Loans);
    }
}

public class SeedData
{
    public Category[] Categories { get; set; } = Array.Empty<Category>();
    public Book[] Books { get; set; } = Array.Empty<Book>();
    public Member[] Members { get; set; } = Array.Empty<Member>();
    public Loan[] Loans { get; set; } = Array.Empty<Loan>();
}
