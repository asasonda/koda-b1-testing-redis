
using KodaStore.Infrastructure.Persistence;
using KodaStore.Application.DTOs;
using KodaStore.Domain.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace KodaStore.Application.Repositories;

public sealed class EfCategoryRepository : ICategoryRepository
{
    private readonly AppDbContext _db;

    public EfCategoryRepository(AppDbContext db)
    {
        _db = db;
    }

    public Task<bool> ExistsByNameAsync(string name, CancellationToken ct)
    {
        return _db.Categories
            .AsNoTracking()
            .AnyAsync(category => category.Name == name, ct);
    }
    public void Add(Category category)
    {
        ArgumentNullException.ThrowIfNull(category);
        _db.Categories.Add(category);
    }

    public async Task<IReadOnlyList<Product>> GetProductsForAssignmentAsync(
        IReadOnlyList<string> productCode,
        CancellationToken ct)
    {
        return await _db.Products
            .AsNoTracking()
            .Where(product => productCode.Contains(product.ProductCode))
            .ToListAsync();
    }
    public async Task<ProductCategoryStateResponse?> GetProductAssignmentAsync(
        string productCode, CancellationToken ct)
    {
        var state = await _db.Products.AsNoTracking()
            .Where(p => p.ProductCode == productCode)
            .Select(p => new
            {
                p.ProductCode,
                p.CategoryId,
                CategoryName = p.CategoryEntity == null ? null : p.CategoryEntity.Name,
                p.RowVersion
            })
            .SingleOrDefaultAsync(ct);
        return state is null ? null : new ProductCategoryStateResponse(
            state.ProductCode, state.CategoryId, state.CategoryName,
            Convert.ToBase64String(state.RowVersion));
    }

    public async Task<CategoryAssignStatus> AssignProductCompareAndSwapAsync(string productCode, int newCategoryId, int? expectedCategoryId,CancellationToken ct)
    {
        var newCategory = await _db.Categories.AsNoTracking()
            .Where(c => c.CategoryId == newCategoryId)
            .Select(c => new { c.Name })
            .SingleOrDefaultAsync(ct);
        if (newCategory is null) return CategoryAssignStatus.CategoryNotFound;

        int updated;
        try
        {
            updated = await _db.Products
                .Where(p => p.ProductCode == productCode && p.CategoryId == expectedCategoryId)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(p => p.CategoryId, newCategoryId)
                    .SetProperty(p => p.Category, newCategory.Name), ct);
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            return CategoryAssignStatus.Conflict;
        }

        if (updated == 1) return CategoryAssignStatus.Updated;

        bool exists = await _db.Products.AsNoTracking()
            .AnyAsync(p => p.ProductCode == productCode, ct);
        return exists ? CategoryAssignStatus.Conflict : CategoryAssignStatus.ProductNotFound;
    }

    public async Task<CategoryProductsResponse?> GetProductsAsync(int categoryId, int page, int pageSize, CancellationToken ct)
    {
        var category = await _db.Categories.AsNoTracking()
            .Where(c => c.CategoryId == categoryId)
            .Select(c => new { c.CategoryId, c.Name })
            .SingleOrDefaultAsync(ct);

        if (category is null) return null;

        var query = _db.Products.AsNoTracking()
            .Where(p => p.CategoryId == categoryId);
        long totalCount = await query.LongCountAsync(ct);
        var items = await query.OrderBy(p => p.ProductCode)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(p => new CategoryProductResponse(
                p.ProductCode, p.Name, p.Price, p.Stock, p.CategoryEntity!.Name))
            .ToArrayAsync(ct);

        return new CategoryProductsResponse(category.CategoryId, category.Name,
            page, pageSize, totalCount, items);
    }
}
