namespace KodaStore.Application.Abstractions.Persistence;

public interface ICacheService
{
    Task<T?> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<T?>> factory,
        TimeSpan expiration,
        CancellationToken ct = default)
        where T : class;

    Task RemoveAsync(string key, CancellationToken ct = default);
}