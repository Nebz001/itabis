using Microsoft.EntityFrameworkCore;
using Itabis.Api.Data;
using Itabis.Api.Dtos;
using Itabis.Api.Entities;
using Itabis.Api.Middleware;

namespace Itabis.Api.Services;

public sealed class UnitService(AppDbContext db) : IUnitService
{
    private const string TagIndex = "UX_AssetUnits_AssetTag_Upper";

    public async Task<PagedResult<UnitDto>> GetPageAsync(UnitListQuery query, CancellationToken cancellationToken)
    {
        var units = db.AssetUnits.AsNoTracking();

        if (query.CategoryId is { } categoryId)
        {
            units = units.Where(u => u.CategoryId == categoryId);
        }

        if (query.State is { } state)
        {
            units = units.Where(u => u.State == state);
        }

        if (query.Condition is { } condition)
        {
            units = units.Where(u => u.Condition == condition);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = TextRules.ContainsPattern(query.Search);
            units = units.Where(u =>
                EF.Functions.ILike(u.AssetTag, pattern)
                || EF.Functions.ILike(u.Name, pattern)
                || EF.Functions.ILike(u.Description!, pattern));
        }

        var totalCount = await units.CountAsync(cancellationToken);
        var items = await ToDto(units
                .OrderBy(u => u.AssetTag)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize))
            .ToListAsync(cancellationToken);

        return new PagedResult<UnitDto>(items, totalCount, query.Page, query.PageSize);
    }

    public async Task<UnitDto> GetAsync(Guid id, CancellationToken cancellationToken)
        => await ToDto(db.AssetUnits.AsNoTracking().Where(u => u.Id == id)).FirstOrDefaultAsync(cancellationToken)
           ?? throw ApiException.NotFound("unit");

    public async Task<UnitDto> CreateAsync(CreateUnitRequest request, CancellationToken cancellationToken)
    {
        var assetTag = request.AssetTag!.ToUpperInvariant();
        var categoryId = await RequireActiveCategoryAsync(request.CategoryId!.Value, cancellationToken);

        if (await db.AssetUnits.AnyAsync(u => u.AssetTag.ToUpper() == assetTag, cancellationToken))
        {
            throw DuplicateTag();
        }

        // State starts as Available, and the id, version and creation time come from the server (A09).
        var unit = new AssetUnit
        {
            AssetTag = assetTag,
            Name = request.Name!.Trim(),
            CategoryId = categoryId,
            Description = TextRules.NullIfBlank(request.Description),
            Condition = request.Condition!.Value,
        };
        db.AssetUnits.Add(unit);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (TextRules.IsUniqueViolation(exception, TagIndex))
        {
            // Two people saved the same tag at the same moment: the unique index decided.
            throw DuplicateTag();
        }

        return await GetAsync(unit.Id, cancellationToken);
    }

    public async Task<UnitDto> UpdateAsync(Guid id, UpdateUnitRequest request, CancellationToken cancellationToken)
    {
        var unit = await db.AssetUnits.FirstOrDefaultAsync(u => u.Id == id, cancellationToken)
                   ?? throw ApiException.NotFound("unit");

        // Checked here as well as by the database, so an old version fails even when nothing would change.
        if (unit.Version != request.Version)
        {
            throw ApiException.VersionConflict();
        }

        // A unit may keep a category that was deactivated later. Only a move needs an active category.
        var categoryId = request.CategoryId!.Value;
        if (categoryId != unit.CategoryId)
        {
            unit.CategoryId = await RequireActiveCategoryAsync(categoryId, cancellationToken);
        }

        unit.Name = request.Name!.Trim();
        unit.Description = TextRules.NullIfBlank(request.Description);
        unit.Condition = request.Condition!.Value;

        try
        {
            // The UPDATE only matches the version that was loaded, so a save that raced with ours fails here.
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw ApiException.VersionConflict();
        }

        return await GetAsync(id, cancellationToken);
    }

    private async Task<Guid> RequireActiveCategoryAsync(Guid categoryId, CancellationToken cancellationToken)
    {
        var isActive = await db.AssetCategories
            .Where(c => c.Id == categoryId)
            .Select(c => (bool?)c.IsActive)
            .FirstOrDefaultAsync(cancellationToken);

        return isActive == true
            ? categoryId
            : throw ApiException.InvalidField("categoryId", "Choose an active category.");
    }

    private static ApiException DuplicateTag()
        => ApiException.Conflict(ApiErrorCodes.DuplicateAssetTag, "This asset tag already exists.");

    // Select straight into the DTO so entities and internal columns never leave this class.
    private static IQueryable<UnitDto> ToDto(IQueryable<AssetUnit> units)
        => units.Select(u => new UnitDto(
            u.Id,
            u.AssetTag,
            u.Name,
            new CategoryRefDto(u.Category.Id, u.Category.Name),
            u.Description,
            u.Condition,
            u.State,
            u.Version,
            u.CreatedAt));
}
