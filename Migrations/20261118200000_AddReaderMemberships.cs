using LibraryManagement.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace LibraryManagement.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261118200000_AddReaderMemberships")]
public class AddReaderMemberships : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "Email", table: "Members", type: "nvarchar(256)", maxLength: 256, nullable: false,
            oldClrType: typeof(string), oldType: "nvarchar(160)", oldMaxLength: 160);

        migrationBuilder.CreateTable(
            name: "ReaderMemberships",
            columns: table => new
            {
                UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                MemberId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReaderMemberships", x => x.UserId);
                table.ForeignKey("FK_ReaderMemberships_Members_MemberId", x => x.MemberId,
                    "Members", "Id", onDelete: ReferentialAction.Cascade);
            });
        migrationBuilder.CreateIndex("IX_ReaderMemberships_MemberId", "ReaderMemberships", "MemberId", unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("ReaderMemberships");
        migrationBuilder.AlterColumn<string>(
            name: "Email", table: "Members", type: "nvarchar(160)", maxLength: 160, nullable: false,
            oldClrType: typeof(string), oldType: "nvarchar(256)", oldMaxLength: 256);
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder) => ReaderLibraryModel.Build(modelBuilder);
}
