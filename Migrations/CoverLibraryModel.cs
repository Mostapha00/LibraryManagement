using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Migrations;

// Historical model after AddBookCoverImages. Earlier migrations stay frozen.
internal static class CoverLibraryModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        ReaderLibraryModel.Build(modelBuilder);
        modelBuilder.Entity("LibraryManagement.Models.Book", b =>
            b.Property<string>("CoverImagePath").HasMaxLength(260).HasColumnType("nvarchar(260)"));
    }
}
