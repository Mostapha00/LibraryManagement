using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LibraryManagement.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class CatalogueBaseline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Categories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 250, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Members",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    FullName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Email = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Members", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Books",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Title = table.Column<string>(type: "TEXT", maxLength: 150, nullable: false),
                    Author = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "TEXT", maxLength: 1500, nullable: false),
                    Isbn = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                    PublishedYear = table.Column<int>(type: "INTEGER", nullable: true),
                    Language = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Tags = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                    CategoryId = table.Column<int>(type: "INTEGER", nullable: false),
                    CoverImagePath = table.Column<string>(type: "TEXT", maxLength: 260, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Books", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Books_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReaderMemberships",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "TEXT", maxLength: 450, nullable: false),
                    MemberId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReaderMemberships", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_ReaderMemberships_Members_MemberId",
                        column: x => x.MemberId,
                        principalTable: "Members",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Loans",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    BookId = table.Column<int>(type: "INTEGER", nullable: false),
                    MemberId = table.Column<int>(type: "INTEGER", nullable: false),
                    BorrowedOn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    DueOn = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ReturnedOn = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Loans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Loans_Books_BookId",
                        column: x => x.BookId,
                        principalTable: "Books",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Loans_Members_MemberId",
                        column: x => x.MemberId,
                        principalTable: "Members",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "Categories",
                columns: new[] { "Id", "Description", "Name" },
                values: new object[,]
                {
                    { 1, "Novels about people, society and relationships.", "Classics" },
                    { 2, "Detective stories and puzzling cases.", "Mystery" },
                    { 3, "Imagined worlds and unusual adventures.", "Fantasy" },
                    { 4, "Journeys, exploration and discovery.", "Adventure" },
                    { 5, "Stories about science, invention and possible futures.", "Science fiction" }
                });

            migrationBuilder.InsertData(
                table: "Members",
                columns: new[] { "Id", "Email", "FullName" },
                values: new object[,]
                {
                    { 1, "ines@example.com", "Ines Gharbi" },
                    { 2, "adam@example.com", "Adam Ben Ali" },
                    { 3, "nour@example.com", "Nour Jaziri" }
                });

            migrationBuilder.InsertData(
                table: "Books",
                columns: new[] { "Id", "Author", "CategoryId", "CoverImagePath", "Description", "Isbn", "Language", "PublishedYear", "Tags", "Title" },
                values: new object[,]
                {
                    { 1, "Jane Austen", 1, null, "Elizabeth Bennet navigates family expectations, first impressions and her changing understanding of Mr Darcy in a story about love and social class.", null, "English", 1813, "relationships, family, society", "Pride and Prejudice" },
                    { 2, "Arthur Conan Doyle", 2, null, "A collection of cases in which Sherlock Holmes and Dr Watson investigate unusual mysteries through observation and deduction.", null, "English", 1892, "detective, short stories, puzzles", "The Adventures of Sherlock Holmes" },
                    { 3, "Lewis Carroll", 3, null, "Alice follows a rabbit into a strange world of talking animals, impossible rules and playful questions about identity.", null, "English", 1865, "imagination, wordplay, adventure", "Alice's Adventures in Wonderland" },
                    { 4, "Jules Verne", 4, null, "Professor Aronnax and his companions travel aboard Captain Nemo's submarine, discovering the oceans while trying to understand their mysterious host.", null, "French", 1870, "ocean, exploration, submarines", "Twenty Thousand Leagues Under the Seas" },
                    { 5, "Mary Shelley", 5, null, "Victor Frankenstein creates a living being and struggles with the consequences of abandoning it. The novel explores responsibility, loneliness and the limits of ambition.", null, "English", 1818, "science, responsibility, isolation", "Frankenstein" },
                    { 6, "Arthur Conan Doyle", 2, null, "Dr Watson meets Sherlock Holmes and joins his investigation of a puzzling death. Their first case links events in London to a much older story.", null, "English", 1887, "detective, investigation, friendship", "A Study in Scarlet" },
                    { 7, "Charlotte Bronte", 1, null, "An orphan grows into an independent governess and faces difficult choices about love, conscience and the life she wants to lead.", null, "English", 1847, "independence, relationships, identity", "Jane Eyre" },
                    { 8, "H. G. Wells", 5, null, "An inventor travels far into the future and encounters two very different societies. His journey raises questions about progress and social division.", null, "English", 1895, "time travel, invention, society", "The Time Machine" }
                });

            migrationBuilder.InsertData(
                table: "Loans",
                columns: new[] { "Id", "BookId", "BorrowedOn", "DueOn", "MemberId", "ReturnedOn" },
                values: new object[,]
                {
                    { 1, 1, new DateTime(2026, 11, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2026, 11, 15, 0, 0, 0, 0, DateTimeKind.Unspecified), 1, null },
                    { 2, 2, new DateTime(2026, 11, 10, 0, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2026, 11, 24, 0, 0, 0, 0, DateTimeKind.Unspecified), 2, null },
                    { 3, 3, new DateTime(2026, 11, 2, 0, 0, 0, 0, DateTimeKind.Unspecified), new DateTime(2026, 11, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), 3, new DateTime(2026, 11, 10, 0, 0, 0, 0, DateTimeKind.Unspecified) }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Books_CategoryId",
                table: "Books",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Categories_Name",
                table: "Categories",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Loans_BookId",
                table: "Loans",
                column: "BookId",
                unique: true,
                filter: "[ReturnedOn] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Loans_MemberId",
                table: "Loans",
                column: "MemberId");

            migrationBuilder.CreateIndex(
                name: "IX_ReaderMemberships_MemberId",
                table: "ReaderMemberships",
                column: "MemberId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Loans");

            migrationBuilder.DropTable(
                name: "ReaderMemberships");

            migrationBuilder.DropTable(
                name: "Books");

            migrationBuilder.DropTable(
                name: "Members");

            migrationBuilder.DropTable(
                name: "Categories");
        }
    }
}
