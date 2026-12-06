using KodaStore.Application.DTOs;
using KodaStore.Domain.Entities;
using KodaStore.Application.Repositories;
using Microsoft.Extensions.Logging;
using KodaStore.Application.Abstractions.Persistence;

namespace KodaStore.Application.Services;

public sealed class ProductService : IProductService
{
    private readonly IProductRepository _repository;
    private readonly ICacheService _cache;
    private readonly ILogger<ProductService> _logger;

    public ProductService(IProductRepository repository, ILogger<ProductService> logger, ICacheService cache)
    {
        _repository = repository;
        _logger = logger;
        _cache = cache;
    }
    public async Task<IReadOnlyList<ProductResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        _logger.LogDebug("Get Product {ProductCode}", cancellationToken);
        var products = await _repository.GetAllAsync(cancellationToken);
        if(products is null)
        {
            _logger.LogInformation("Data product kosong");
            return null!;
        }

        return products.Select(ProductResponse.FromModel).ToArray();
    }

    public Task<ProductResponse?> GetByCodeAsync(string productCode, CancellationToken ct)
    {
        var normalizedCode = productCode.Trim().ToUpperInvariant();
        var cacheKey = $"product:{normalizedCode}";
        return _cache.GetOrCreateAsync<ProductResponse>(cacheKey, async token =>
        {
            var product = await _repository.GetByCodeAsync(normalizedCode, token);
            return product is null ? null :
                ProductResponse.FromModel(product);

        },
        TimeSpan.FromMinutes(2), ct);
    }

    public async Task<ProductResponse?> CreateAsync(
        ProductRequest request,
        CancellationToken cancellationToken)
    {
        var product = new Product(
            request.ProductCode,
            request.Name,
            request.Price,
            request.Stock,
            request.Category);

        var created = await _repository.TryAddAsync(
            product,
            cancellationToken);

        return created
            ? ProductResponse.FromModel(product)
            : null;
    }

    public async Task<ProductResponse?> UpdateAsync(
        string productCode,
        UpdateProductRequest request,
        CancellationToken cancellationToken)
    {
        var product = new Product(
            productCode,
            request.Name,
            request.Price,
            request.Stock,
            request.Category);

        var updated = await _repository.TryUpdateAsync(
            product,
            cancellationToken);
        var normalizedCode = productCode.Trim().ToUpperInvariant();
        await _cache.RemoveAsync($"product: {normalizedCode}");
        return updated
            ? ProductResponse.FromModel(product)
            : null;
    }


    public async Task<bool> DeleteAsync(
        string productCode,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(productCode) || productCode.Trim().Length > 30)
        {
            return false;
        }

        var deleted = await _repository.TryDeleteAsync(productCode, cancellationToken);
        if (!deleted) return false;

        var normalizedCode = productCode.Trim().ToUpperInvariant();
        await _cache.RemoveAsync($"product: {normalizedCode}");
        return true;
    }
}
