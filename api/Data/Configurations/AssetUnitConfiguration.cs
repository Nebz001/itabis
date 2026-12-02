using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SitesLend.Api.Entities;

namespace SitesLend.Api.Data.Configurations;

public class AssetUnitConfiguration : IEntityTypeConfiguration<AssetUnit>
{
    public void Configure(EntityTypeBuilder<AssetUnit> builder)
    {
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).ValueGeneratedNever();

        builder.Property(u => u.AssetTag).IsRequired().HasMaxLength(30);
        // The unique index on upper("AssetTag") (ERD 6.1) is created with SQL in the AlignWithErdV2
        // migration, because EF Core and Npgsql cannot describe expression indexes. EF does not know it.

        builder.Property(u => u.Name).IsRequired().HasMaxLength(120);

        builder.Property(u => u.Description).HasMaxLength(500);

        // Enums are stored as readable text, not numbers.
        builder.Property(u => u.Condition).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(u => u.State).HasConversion<string>().HasMaxLength(20).IsRequired();

        builder.Property(u => u.CreatedAt).IsRequired();

        // ERD 6.2 and 6.3: the database accepts only the known values, and State is indexed for the availability filter.
        builder.HasIndex(u => u.State);
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("CK_AssetUnits_Condition", "\"Condition\" IN ('Good', 'Fair', 'Damaged')");
            t.HasCheckConstraint(
                "CK_AssetUnits_State",
                "\"State\" IN ('Available', 'Reserved', 'Assigned', 'UnderRepair', 'Archived')");
        });

        // Npgsql maps a uint row version to the xmin system column, so no column is created.
        builder.Property(u => u.Version).IsRowVersion();

        builder.HasOne(u => u.Category)
            .WithMany(c => c.Units)
            .HasForeignKey(u => u.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
