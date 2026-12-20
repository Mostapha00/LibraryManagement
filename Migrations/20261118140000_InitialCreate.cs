using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using LibraryManagement.Data;

#nullable disable

namespace LibraryManagement.Migrations;

// Handwritten initial SQL Server schema. Seed records remain fixed for this migration.
[DbContext(typeof(ApplicationDbContext))]
[Migration("20261118140000_InitialCreate")]
public class InitialCreate : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Categories",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                Description = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Categories", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Members",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                FullName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Email = table.Column<string>(type: "nvarchar(160)", maxLength: 160, nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Members", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Books",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                Author = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Description = table.Column<string>(type: "nvarchar(1500)", maxLength: 1500, nullable: false),
                Isbn = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                PublishedYear = table.Column<int>(type: "int", nullable: true),
                Language = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                Tags = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                CategoryId = table.Column<int>(type: "int", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Books", x => x.Id);
                table.ForeignKey("FK_Books_Categories_CategoryId", x => x.CategoryId, "Categories", "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Loans",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                BookId = table.Column<int>(type: "int", nullable: false),
                MemberId = table.Column<int>(type: "int", nullable: false),
                BorrowedOn = table.Column<DateTime>(type: "datetime2", nullable: false),
                DueOn = table.Column<DateTime>(type: "datetime2", nullable: false),
                ReturnedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Loans", x => x.Id);
                table.ForeignKey("FK_Loans_Books_BookId", x => x.BookId, "Books", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_Loans_Members_MemberId", x => x.MemberId, "Members", "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.InsertData(
            table: "Categories",
            columns: new[] { "Id", "Name", "Description" },
            values: new object[,]
            {
                { 1, "Classics", "Novels about people, society and relationships." },
                { 2, "Mystery", "Detective stories and puzzling cases." },
                { 3, "Fantasy", "Imagined worlds and unusual adventures." },
                { 4, "Adventure", "Journeys, exploration and discovery." },
                { 5, "Science fiction", "Stories about science, invention and possible futures." },
            });

        migrationBuilder.InsertData(
            table: "Members",
            columns: new[] { "Id", "FullName", "Email" },
            values: new object[,]
            {
                { 1, "Ines Gharbi", "ines@example.com" },
                { 2, "Adam Ben Ali", "adam@example.com" },
                { 3, "Nour Jaziri", "nour@example.com" },
            });

        migrationBuilder.InsertData(
            table: "Books",
            columns: new[] { "Id", "Title", "Author", "Description", "Isbn", "PublishedYear", "Language", "Tags", "CategoryId" },
            values: new object[,]
            {
                { 1, "Pride and Prejudice", "Jane Austen", "Elizabeth Bennet navigates family expectations, first impressions and her changing understanding of Mr Darcy in a story about love and social class.", null, 1813, "English", "relationships, family, society", 1 },
                { 2, "The Adventures of Sherlock Holmes", "Arthur Conan Doyle", "A collection of cases in which Sherlock Holmes and Dr Watson investigate unusual mysteries through observation and deduction.", null, 1892, "English", "detective, short stories, puzzles", 2 },
                { 3, "Alice's Adventures in Wonderland", "Lewis Carroll", "Alice follows a rabbit into a strange world of talking animals, impossible rules and playful questions about identity.", null, 1865, "English", "imagination, wordplay, adventure", 3 },
                { 4, "Twenty Thousand Leagues Under the Seas", "Jules Verne", "Professor Aronnax and his companions travel aboard Captain Nemo's submarine, discovering the oceans while trying to understand their mysterious host.", null, 1870, "French", "ocean, exploration, submarines", 4 },
                { 5, "Frankenstein", "Mary Shelley", "Victor Frankenstein creates a living being and struggles with the consequences of abandoning it. The novel explores responsibility, loneliness and the limits of ambition.", null, 1818, "English", "science, responsibility, isolation", 5 },
                { 6, "A Study in Scarlet", "Arthur Conan Doyle", "Dr Watson meets Sherlock Holmes and joins his investigation of a puzzling death. Their first case links events in London to a much older story.", null, 1887, "English", "detective, investigation, friendship", 2 },
                { 7, "Jane Eyre", "Charlotte Bronte", "An orphan grows into an independent governess and faces difficult choices about love, conscience and the life she wants to lead.", null, 1847, "English", "independence, relationships, identity", 1 },
                { 8, "The Time Machine", "H. G. Wells", "An inventor travels far into the future and encounters two very different societies. His journey raises questions about progress and social division.", null, 1895, "English", "time travel, invention, society", 5 },
            });

        migrationBuilder.InsertData(
            table: "Loans",
            columns: new[] { "Id", "BookId", "MemberId", "BorrowedOn", "DueOn", "ReturnedOn" },
            values: new object[,]
            {
                { 1, 1, 1, new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2026, 11, 15, 0, 0, 0, DateTimeKind.Unspecified), null },
                { 2, 2, 2, new DateTime(2026, 11, 10, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2026, 11, 24, 0, 0, 0, DateTimeKind.Unspecified), null },
                { 3, 3, 3, new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2026, 11, 16, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2026, 11, 10, 0, 0, 0, DateTimeKind.Unspecified) },
            });

        migrationBuilder.CreateIndex("IX_Categories_Name", "Categories", "Name", unique: true);
        migrationBuilder.CreateIndex("IX_Books_CategoryId", "Books", "CategoryId");
        migrationBuilder.CreateIndex("IX_Loans_MemberId", "Loans", "MemberId");
        migrationBuilder.CreateIndex("IX_Loans_BookId", "Loans", "BookId", unique: true, filter: "[ReturnedOn] IS NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("Loans");
        migrationBuilder.DropTable("Books");
        migrationBuilder.DropTable("Members");
        migrationBuilder.DropTable("Categories");
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder)
        => InitialLibraryModel.Build(modelBuilder);
}
