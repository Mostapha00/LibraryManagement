using LibraryManagement.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace LibraryManagement.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261220120000_AddBookCoverImages")]
public class AddBookCoverImages : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "CoverImagePath", table: "Books", type: "nvarchar(260)", maxLength: 260, nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "CoverImagePath", table: "Books");
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder) => CoverLibraryModel.Build(modelBuilder);
}
