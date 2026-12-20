using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Migrations;

// Historical model after AddReaderMemberships. The original migration stays frozen.
internal static class ReaderLibraryModel
{
    internal static void Build(ModelBuilder modelBuilder)
    {
        InitialLibraryModel.Build(modelBuilder);
        modelBuilder.Entity("LibraryManagement.Models.Member", b =>
            b.Property<string>("Email").IsRequired().HasMaxLength(256).HasColumnType("nvarchar(256)"));

        modelBuilder.Entity("LibraryManagement.Models.ReaderMembership", b =>
        {
            b.Property<string>("UserId").HasMaxLength(450).HasColumnType("nvarchar(450)");
            b.Property<int>("MemberId").HasColumnType("int");
            b.HasKey("UserId");
            b.HasIndex("MemberId").IsUnique();
            b.ToTable("ReaderMemberships");
            b.HasOne("LibraryManagement.Models.Member", "Member").WithOne()
                .HasForeignKey("LibraryManagement.Models.ReaderMembership", "MemberId")
                .OnDelete(DeleteBehavior.Cascade).IsRequired();
            b.Navigation("Member");
        });
    }
}
