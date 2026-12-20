using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

#nullable enable

namespace LibraryManagement.Migrations;

// Historical model for InitialCreate. Keep these definitions and seed values frozen.
// The initial migration and its model snapshot share this one historical definition.
internal static class InitialLibraryModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        modelBuilder.HasAnnotation("ProductVersion", "8.0.34")
            .HasAnnotation("Relational:MaxIdentifierLength", 128);
        SqlServerModelBuilderExtensions.UseIdentityColumns(modelBuilder);

        modelBuilder.Entity("LibraryManagement.Models.Category", b =>
        {
            b.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int");
            SqlServerPropertyBuilderExtensions.UseIdentityColumn(b.Property<int>("Id"));
            b.Property<string>("Name").IsRequired().HasMaxLength(60).HasColumnType("nvarchar(60)");
            b.Property<string>("Description").HasMaxLength(250).HasColumnType("nvarchar(250)");
            b.HasKey("Id");
            b.HasIndex("Name").IsUnique();
            b.ToTable("Categories");
            b.HasData(
                new { Id = 1, Name = "Classics", Description = "Novels about people, society and relationships." },
                new { Id = 2, Name = "Mystery", Description = "Detective stories and puzzling cases." },
                new { Id = 3, Name = "Fantasy", Description = "Imagined worlds and unusual adventures." },
                new { Id = 4, Name = "Adventure", Description = "Journeys, exploration and discovery." },
                new { Id = 5, Name = "Science fiction", Description = "Stories about science, invention and possible futures." });
        });

        modelBuilder.Entity("LibraryManagement.Models.Member", b =>
        {
            b.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int");
            SqlServerPropertyBuilderExtensions.UseIdentityColumn(b.Property<int>("Id"));
            b.Property<string>("FullName").IsRequired().HasMaxLength(100).HasColumnType("nvarchar(100)");
            b.Property<string>("Email").IsRequired().HasMaxLength(160).HasColumnType("nvarchar(160)");
            b.HasKey("Id");
            b.ToTable("Members");
            b.HasData(
                new { Id = 1, FullName = "Ines Gharbi", Email = "ines@example.com" },
                new { Id = 2, FullName = "Adam Ben Ali", Email = "adam@example.com" },
                new { Id = 3, FullName = "Nour Jaziri", Email = "nour@example.com" });
        });

        modelBuilder.Entity("LibraryManagement.Models.Book", b =>
        {
            b.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int");
            SqlServerPropertyBuilderExtensions.UseIdentityColumn(b.Property<int>("Id"));
            b.Property<string>("Title").IsRequired().HasMaxLength(150).HasColumnType("nvarchar(150)");
            b.Property<string>("Author").IsRequired().HasMaxLength(100).HasColumnType("nvarchar(100)");
            b.Property<string>("Description").IsRequired().HasMaxLength(1500).HasColumnType("nvarchar(1500)");
            b.Property<string>("Isbn").HasMaxLength(20).HasColumnType("nvarchar(20)");
            b.Property<int?>("PublishedYear").HasColumnType("int");
            b.Property<string>("Language").IsRequired().HasMaxLength(40).HasColumnType("nvarchar(40)");
            b.Property<string>("Tags").HasMaxLength(200).HasColumnType("nvarchar(200)");
            b.Property<int>("CategoryId").HasColumnType("int");
            b.HasKey("Id");
            b.HasIndex("CategoryId");
            b.ToTable("Books");
            b.HasData(
                new { Id = 1, Title = "Pride and Prejudice", Author = "Jane Austen", Description = "Elizabeth Bennet navigates family expectations, first impressions and her changing understanding of Mr Darcy in a story about love and social class.", Isbn = (string?)null, PublishedYear = (int?)1813, Language = "English", Tags = "relationships, family, society", CategoryId = 1 },
                new { Id = 2, Title = "The Adventures of Sherlock Holmes", Author = "Arthur Conan Doyle", Description = "A collection of cases in which Sherlock Holmes and Dr Watson investigate unusual mysteries through observation and deduction.", Isbn = (string?)null, PublishedYear = (int?)1892, Language = "English", Tags = "detective, short stories, puzzles", CategoryId = 2 },
                new { Id = 3, Title = "Alice's Adventures in Wonderland", Author = "Lewis Carroll", Description = "Alice follows a rabbit into a strange world of talking animals, impossible rules and playful questions about identity.", Isbn = (string?)null, PublishedYear = (int?)1865, Language = "English", Tags = "imagination, wordplay, adventure", CategoryId = 3 },
                new { Id = 4, Title = "Twenty Thousand Leagues Under the Seas", Author = "Jules Verne", Description = "Professor Aronnax and his companions travel aboard Captain Nemo's submarine, discovering the oceans while trying to understand their mysterious host.", Isbn = (string?)null, PublishedYear = (int?)1870, Language = "French", Tags = "ocean, exploration, submarines", CategoryId = 4 },
                new { Id = 5, Title = "Frankenstein", Author = "Mary Shelley", Description = "Victor Frankenstein creates a living being and struggles with the consequences of abandoning it. The novel explores responsibility, loneliness and the limits of ambition.", Isbn = (string?)null, PublishedYear = (int?)1818, Language = "English", Tags = "science, responsibility, isolation", CategoryId = 5 },
                new { Id = 6, Title = "A Study in Scarlet", Author = "Arthur Conan Doyle", Description = "Dr Watson meets Sherlock Holmes and joins his investigation of a puzzling death. Their first case links events in London to a much older story.", Isbn = (string?)null, PublishedYear = (int?)1887, Language = "English", Tags = "detective, investigation, friendship", CategoryId = 2 },
                new { Id = 7, Title = "Jane Eyre", Author = "Charlotte Bronte", Description = "An orphan grows into an independent governess and faces difficult choices about love, conscience and the life she wants to lead.", Isbn = (string?)null, PublishedYear = (int?)1847, Language = "English", Tags = "independence, relationships, identity", CategoryId = 1 },
                new { Id = 8, Title = "The Time Machine", Author = "H. G. Wells", Description = "An inventor travels far into the future and encounters two very different societies. His journey raises questions about progress and social division.", Isbn = (string?)null, PublishedYear = (int?)1895, Language = "English", Tags = "time travel, invention, society", CategoryId = 5 });
        });

        modelBuilder.Entity("LibraryManagement.Models.Loan", b =>
        {
            b.Property<int>("Id").ValueGeneratedOnAdd().HasColumnType("int");
            SqlServerPropertyBuilderExtensions.UseIdentityColumn(b.Property<int>("Id"));
            b.Property<int>("BookId").HasColumnType("int");
            b.Property<int>("MemberId").HasColumnType("int");
            b.Property<DateTime>("BorrowedOn").HasColumnType("datetime2");
            b.Property<DateTime>("DueOn").HasColumnType("datetime2");
            b.Property<DateTime?>("ReturnedOn").HasColumnType("datetime2");
            b.HasKey("Id");
            b.HasIndex("BookId").IsUnique().HasFilter("[ReturnedOn] IS NULL");
            b.HasIndex("MemberId");
            b.ToTable("Loans");
            b.HasData(
                new { Id = 1, BookId = 1, MemberId = 1, BorrowedOn = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Unspecified), DueOn = new DateTime(2026, 11, 15, 0, 0, 0, DateTimeKind.Unspecified), ReturnedOn = (DateTime?)null },
                new { Id = 2, BookId = 2, MemberId = 2, BorrowedOn = new DateTime(2026, 11, 10, 0, 0, 0, DateTimeKind.Unspecified), DueOn = new DateTime(2026, 11, 24, 0, 0, 0, DateTimeKind.Unspecified), ReturnedOn = (DateTime?)null },
                new { Id = 3, BookId = 3, MemberId = 3, BorrowedOn = new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Unspecified), DueOn = new DateTime(2026, 11, 16, 0, 0, 0, DateTimeKind.Unspecified), ReturnedOn = (DateTime?)new DateTime(2026, 11, 10, 0, 0, 0, DateTimeKind.Unspecified) });
        });

        modelBuilder.Entity("LibraryManagement.Models.Book", b =>
        {
            b.HasOne("LibraryManagement.Models.Category", "Category").WithMany("Books")
                .HasForeignKey("CategoryId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.Navigation("Category");
        });

        modelBuilder.Entity("LibraryManagement.Models.Loan", b =>
        {
            b.HasOne("LibraryManagement.Models.Book", "Book").WithMany("Loans")
                .HasForeignKey("BookId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.HasOne("LibraryManagement.Models.Member", "Member").WithMany("Loans")
                .HasForeignKey("MemberId").OnDelete(DeleteBehavior.Restrict).IsRequired();
            b.Navigation("Book");
            b.Navigation("Member");
        });

        modelBuilder.Entity("LibraryManagement.Models.Category", b => b.Navigation("Books"));
        modelBuilder.Entity("LibraryManagement.Models.Book", b => b.Navigation("Loans"));
        modelBuilder.Entity("LibraryManagement.Models.Member", b => b.Navigation("Loans"));
    }
}
