using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace KodaStore.Infrastructure.Caching;

public static class RedisConfiguration
{
    public static IServiceCollection AddRedisCaching(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Redis");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Redis connection string");
        }

        var instanceName = configuration["Redis:InstanceName"] ?? "KodaStore:";
        services.AddStackExchangeRedisCache(option =>
        {
            option.Configuration = connectionString;
            option.InstanceName = instanceName;
        });

        return services;
    }
}