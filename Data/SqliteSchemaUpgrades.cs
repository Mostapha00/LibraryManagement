using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Data;

public static class SqliteSchemaUpgrades
{
    // The original SQLite demo uses EnsureCreated, which cannot upgrade an existing
    // schema. This additive, repeatable upgrade preserves all catalogue and loan rows.
    public static async Task AddReaderMembershipsAsync(ApplicationDbContext context)
    {
        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS "ReaderMemberships" (
                "UserId" TEXT NOT NULL CONSTRAINT "PK_ReaderMemberships" PRIMARY KEY,
                "MemberId" INTEGER NOT NULL,
                CONSTRAINT "FK_ReaderMemberships_Members_MemberId"
                    FOREIGN KEY ("MemberId") REFERENCES "Members" ("Id") ON DELETE CASCADE
            );
            """);
        await context.Database.ExecuteSqlRawAsync("""
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_ReaderMemberships_MemberId"
                ON "ReaderMemberships" ("MemberId");
            """);
        await transaction.CommitAsync();
    }

    // Adds the optional cover photo column to an existing Books table. A fresh database
    // already has it from EnsureCreated, so the column is only added when it is missing.
    public static async Task AddBookCoverImagesAsync(ApplicationDbContext context)
    {
        var hasColumn = await context.Database.SqlQueryRaw<int>("""
            SELECT COUNT(*) AS "Value" FROM pragma_table_info('Books') WHERE "name" = 'CoverImagePath'
            """).SingleAsync() > 0;
        if (!hasColumn)
            await context.Database.ExecuteSqlRawAsync("""ALTER TABLE "Books" ADD COLUMN "CoverImagePath" TEXT NULL;""");
    }
}
