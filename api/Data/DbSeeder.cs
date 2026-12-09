using Microsoft.EntityFrameworkCore;
using Itabis.Api.Entities;

namespace Itabis.Api.Data;

/// <summary>Development sample data. Synthetic only. Program.cs calls it in Development only.</summary>
public class DbSeeder(AppDbContext db)
{
    /// <summary>
    /// Adds any demo category (by name) and demo unit (by asset tag) that is missing. Rows that already exist are
    /// never changed, so a developer database seeded by an older version just gets the new rows. Needs more than
    /// 20 units so paging can be tested, and every state, every condition and one inactive category.
    /// </summary>
    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var categories = await db.AssetCategories.ToListAsync(cancellationToken);
        var existingTags = (await db.AssetUnits.Select(u => u.AssetTag).ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        AssetCategory Category(string name, string description, bool isActive = true)
        {
            var existing = categories.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
            if (existing is not null)
            {
                return existing;
            }

            var created = new AssetCategory { Name = name, Description = description, IsActive = isActive };
            db.AssetCategories.Add(created);
            categories.Add(created);
            return created;
        }

        var laptops = Category("Laptops", "Portable computers for staff and trainees.");
        var projectors = Category("Projectors", "Meeting room and training projectors.");
        var monitors = Category("Monitors", "External display screens.");
        var accessories = Category("Accessories", "Cables, adapters and peripherals.");
        var legacy = Category("Legacy Equipment", "Old equipment kept for history, no longer lent.", isActive: false);

        AssetUnit[] demoUnits =
        [
            Unit("LAP-0001", "Demo Laptop 01", laptops, "14-inch demo laptop", AssetCondition.Good, AssetState.Available),
            Unit("LAP-0002", "Demo Laptop 02", laptops, "14-inch demo laptop", AssetCondition.Good, AssetState.Assigned),
            Unit("LAP-0003", "Demo Laptop 03", laptops, "15-inch demo laptop", AssetCondition.Fair, AssetState.Reserved),
            Unit("LAP-0004", "Demo Laptop 04", laptops, "15-inch demo laptop, cracked hinge", AssetCondition.Damaged, AssetState.UnderRepair),
            Unit("LAP-0005", "Demo Laptop 05", laptops, "14-inch demo laptop", AssetCondition.Good, AssetState.Available),
            Unit("LAP-0006", "Demo Laptop 06", laptops, "13-inch demo laptop", AssetCondition.Fair, AssetState.Available),
            Unit("LAP-0007", "Demo Laptop 07", laptops, "15-inch demo laptop", AssetCondition.Good, AssetState.Assigned),
            Unit("LAP-0008", "Demo Laptop 08", laptops, "14-inch demo laptop", AssetCondition.Good, AssetState.Available),
            Unit("PRJ-0001", "Demo Projector 01", projectors, "Short-throw demo projector", AssetCondition.Good, AssetState.Available),
            Unit("PRJ-0002", "Demo Projector 02", projectors, "Demo projector, old lamp", AssetCondition.Fair, AssetState.Archived),
            Unit("PRJ-0003", "Demo Projector 03", projectors, "Portable demo projector", AssetCondition.Good, AssetState.Reserved),
            Unit("MON-0001", "Demo Monitor 01", monitors, "24-inch demo monitor", AssetCondition.Good, AssetState.Available),
            Unit("MON-0002", "Demo Monitor 02", monitors, "24-inch demo monitor", AssetCondition.Good, AssetState.Assigned),
            Unit("MON-0003", "Demo Monitor 03", monitors, "27-inch demo monitor, dead pixels", AssetCondition.Damaged, AssetState.UnderRepair),
            Unit("MON-0004", "Demo Monitor 04", monitors, "27-inch demo monitor", AssetCondition.Good, AssetState.Available),
            Unit("MON-0005", "Demo Monitor 05", monitors, "24-inch demo monitor", AssetCondition.Fair, AssetState.Available),
            Unit("MON-0006", "Demo Monitor 06", monitors, "32-inch demo monitor", AssetCondition.Good, AssetState.Available),
            Unit("ACC-0001", "Demo Docking Station 01", accessories, "USB-C docking station", AssetCondition.Good, AssetState.Available),
            Unit("ACC-0002", "Demo HDMI Cable 01", accessories, "HDMI cable, 3 m", AssetCondition.Fair, AssetState.Available),
            Unit("ACC-0003", "Demo Presenter Remote 01", accessories, "Wireless presenter remote", AssetCondition.Good, AssetState.Reserved),
            Unit("ACC-0004", "Demo USB-C Hub 01", accessories, "USB-C hub with HDMI and card reader", AssetCondition.Good, AssetState.Available),
            Unit("ACC-0005", "Demo Keyboard 01", accessories, "Wireless keyboard", AssetCondition.Good, AssetState.Available),
            Unit("ACC-0006", "Demo Mouse 01", accessories, "Wireless mouse", AssetCondition.Fair, AssetState.Available),
            Unit("ACC-0007", "Demo Webcam 01", accessories, "1080p webcam", AssetCondition.Good, AssetState.Assigned),
            Unit("ACC-0008", "Demo Headset 01", accessories, "USB headset with microphone", AssetCondition.Good, AssetState.Available),
            Unit("LEG-0001", "Demo Docking Station (old)", legacy, "Old docking station, retired", AssetCondition.Fair, AssetState.Archived),
        ];

        foreach (var unit in demoUnits)
        {
            if (existingTags.Add(unit.AssetTag))
            {
                db.AssetUnits.Add(unit);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Runs the seeder from a new scope and never throws. If the database is down or not
    /// migrated yet, the API still starts and the reason goes to the log.
    /// Refuses to run unless the environment is Development, so Testing and Production are never seeded.
    /// </summary>
    public static async Task RunSafelyAsync(IServiceProvider services)
    {
        if (!services.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            services.GetRequiredService<ILogger<DbSeeder>>()
                .LogWarning("Seeding refused: the environment is not Development.");
            return;
        }

        try
        {
            using var scope = services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync();
        }
        catch (Exception ex)
        {
            services.GetRequiredService<ILogger<DbSeeder>>()
                .LogWarning(ex, "Development seeding skipped (is the database migrated?)");
        }
    }

    private static AssetUnit Unit(string tag, string name, AssetCategory category, string description, AssetCondition condition, AssetState state)
        => new()
        {
            AssetTag = tag,
            Name = name,
            Category = category,
            Description = description,
            Condition = condition,
            State = state,
        };
}
