using KodaStore.Application.DTOs;
using KodaStore.Domain.Entities;

namespace KodaStore.Application.Repositories;

public interface ICategoryRepository
{
    Task<bool> ExistsByNameAsync(string name, CancellationToken ct);
    void Add(Category category);
    Task<IReadOnlyList<Product>> GetProductsForAssignmentAsync(IReadOnlyList<string> productCode, CancellationToken ct);
    Task<CategoryProductsResponse?> GetProductsAsync(int categoryId, int page, int pageSize, CancellationToken ct);
    Task<ProductCategoryStateResponse?> GetProductAssignmentAsync(string productCode, CancellationToken ct);
    Task<CategoryAssignStatus> AssignProductCompareAndSwapAsync(string productCode, int NewCategoryId, int? expectedCategoryId, CancellationToken ct);
}
