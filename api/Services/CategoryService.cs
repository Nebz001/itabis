using Microsoft.EntityFrameworkCore;
using Itabis.Api.Data;
using Itabis.Api.Dtos;
using Itabis.Api.Entities;
using Itabis.Api.Middleware;

namespace Itabis.Api.Services;

public sealed class CategoryService(AppDbContext db) : ICategoryService
{
    private const string NameIndex = "UX_AssetCategories_Name_Lower_Active";

    public async Task<PagedResult<CategoryDto>> GetPageAsync(CategoryListQuery query, CancellationToken cancellationToken)
    {
        var categories = db.AssetCategories.AsNoTracking();

        if (query.IsActive is { } isActive)
        {
            categories = categories.Where(c => c.IsActive == isActive);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = TextRules.ContainsPattern(query.Search);
            categories = categories.Where(c =>
                EF.Functions.ILike(c.Name, pattern) || EF.Functions.ILike(c.Description!, pattern));
        }

        var totalCount = await categories.CountAsync(cancellationToken);
        var items = await categories
            .OrderBy(c => c.Name.ToLower())
            .ThenBy(c => c.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(c => new CategoryDto(c.Id, c.Name, c.Description, c.IsActive, c.CreatedAt))
            .ToListAsync(cancellationToken);

        return new PagedResult<CategoryDto>(items, totalCount, query.Page, query.PageSize);
    }

    public async Task<CategoryDto> CreateAsync(CreateCategoryRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name!.Trim();
        await EnsureNameIsFreeAsync(name, exceptId: null, cancellationToken);

        var category = new AssetCategory { Name = name, Description = TextRules.NullIfBlank(request.Description) };
        db.AssetCategories.Add(category);
        await SaveAsync(cancellationToken);

        return ToDto(category);
    }

    public async Task<CategoryDto> UpdateAsync(Guid id, UpdateCategoryRequest request, CancellationToken cancellationToken)
    {
        var category = await db.AssetCategories.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
                       ?? throw ApiException.NotFound("category");

        var name = request.Name!.Trim();
        var isActive = request.IsActive!.Value;

        // Names only have to be unique among active categories, so an inactive one may share a name.
        if (isActive)
        {
            await EnsureNameIsFreeAsync(name, exceptId: id, cancellationToken);
        }

        category.Name = name;
        category.Description = TextRules.NullIfBlank(request.Description);
        category.IsActive = isActive;
        await SaveAsync(cancellationToken);

        return ToDto(category);
    }

    private async Task EnsureNameIsFreeAsync(string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        var lowered = name.ToLowerInvariant();
        var taken = await db.AssetCategories.AnyAsync(
            c => c.IsActive && c.Id != exceptId && c.Name.ToLower() == lowered, cancellationToken);
        if (taken)
        {
            throw DuplicateName();
        }
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (TextRules.IsUniqueViolation(exception, NameIndex))
        {
            // Two people saved the same name at the same moment: the unique index decided.
            throw DuplicateName();
        }
    }

    private static ApiException DuplicateName()
        => ApiException.Conflict(ApiErrorCodes.DuplicateCategoryName, "A category with this name already exists.");

    private static CategoryDto ToDto(AssetCategory c) => new(c.Id, c.Name, c.Description, c.IsActive, c.CreatedAt);
}
