using System.IdentityModel.Tokens.Jwt;
using System.Threading.RateLimiting;
using KodaStore.Api.Middleware;
using KodaStore.Application.Security;
using KodaStore.Infrastructure;
using KodaStore.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.Http.Resilience;
using KodaStore.Infrastructure.Caching;
using Microsoft.Extensions.Caching.Distributed;
using KodaStore.Infrastructure.Persistence;
using Polly.CircuitBreaker;
using Polly.Timeout;
using KodaStore.Api.Middlewares;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using KodaStore.Application.Abstractions.Persistence;

var builder = WebApplication.CreateBuilder(args);


builder.Services.AddControllersWithViews();
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails(options =>
    {
        options.CustomizeProblemDetails = context =>
            context.ProblemDetails.Extensions["correlationId"] = context.HttpContext.TraceIdentifier;
    }
);

builder.Services.AddApplication();

if (builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddDistributedMemoryCache();
}
else
{
    builder.Services.AddRedisCaching(builder.Configuration);
}
builder.Services.AddScoped<ICacheService, RedisCacheService>();


builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>(
        name: "sql-server",
        tags: new[] { "ready" }
    );

var jwtOption = builder.Configuration
    .GetSection(JwtOptions
    .SectionName).Get<JwtOptions>() ?? throw new InvalidOperationException("Konfigurasi JWT belum tersedia");

if (string.IsNullOrWhiteSpace(jwtOption.Issuer))
{
    throw new InvalidOperationException("Jwt: Issuer wajib diisi");
}

if (string.IsNullOrWhiteSpace(jwtOption.Audience))
{
    throw new InvalidOperationException("Jwt: Audience wajib diisi");
}

if (jwtOption.AccessTokenMinutes is < 1 or > 60)
{
    throw new InvalidOperationException("Jwt: ACCESS Token Minutes antara 1 - 60");
}
byte[] signingKeyBytes;
try
{
    signingKeyBytes = Convert.FromBase64String(jwtOption.SigningKeyBase64);
}
catch (FormatException e)
{
    throw new InvalidOperationException("Jwt: SigingKeyBase64 tidak menggunakan Base64 yg valid", e);
}

// HS256
if (signingKeyBytes.Length < 32)
{
    throw new InvalidOperationException("JWT signing key minimal harus 32 byte");
}

var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? [];

builder.Services.AddCors(option =>
{
    option.AddPolicy("ReactClient", policy =>
    {
        policy.WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()
        .WithExposedHeaders(CorrelationIdMiddleware.HeaderName)
        .AllowCredentials();
    });
});

builder.Services.AddRateLimiter(option =>
{
    option.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    option.AddConcurrencyLimiter("category-writes", limiter =>
    {
        limiter.PermitLimit = 8;
        limiter.QueueLimit = 0;
    });

    option.AddPolicy("auth-login", context =>
    {
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "Nihil";

        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: $"login:{ip}",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(3),
                QueueLimit = 0,
                AutoReplenishment = true
            }
        );
    });

    option.AddPolicy("auth-register", context =>
    {
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "Nihil";

        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: $"register:{ip}",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(10),
                QueueLimit = 0,
                AutoReplenishment = true
            }
        );
    });

    option.AddPolicy("auth-refresh", context =>
    {
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "Nihil";

        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: $"refresh:{ip}",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(2),
                QueueLimit = 0,
                AutoReplenishment = true
            }
        );
    });
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(option =>
    {
        option.MapInboundClaims = false;
        option.IncludeErrorDetails = false;
        option.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOption.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOption.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(signingKeyBytes),
            RequireSignedTokens = true,
            ValidAlgorithms = [
                SecurityAlgorithms.HmacSha256
            ],
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = JwtRegisteredClaimNames.Sub,
            RoleClaimType = "role"
        };
    });
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(AppPolicies.CanManageCategory, policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireRole(AppRoles.Admin);
    });

    options.AddPolicy(AppPolicies.CanManageProduct, policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireRole(AppRoles.Admin);
    });
});


if (builder.Environment.IsDevelopment())
{
    builder.Services
    .AddHttpClient("Shipping", client =>
    {
        var baseUrl = builder.Configuration["ExternalServices:Shipping:BaseUrl"];

        client.BaseAddress = new Uri(
            baseUrl ?? throw new InvalidOperationException(
                "Shipping baseUrl belum tersedia"));
        client.Timeout = Timeout.InfiniteTimeSpan;
    })
    .AddStandardResilienceHandler(option =>
    {
        // Timeout
        option.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(12);
        // Retry
        option.AttemptTimeout.Timeout = TimeSpan.FromSeconds(3);
        option.Retry.MaxRetryAttempts = 2;
        option.Retry.Delay = TimeSpan.FromMilliseconds(500);
        option.Retry.UseJitter = true;
        option.Retry.DisableForUnsafeHttpMethods();

        // Circuit
        option.CircuitBreaker.FailureRatio = 0.5;
        option.CircuitBreaker.MinimumThroughput = 4;
        option.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(20);
        option.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(10);
    });
}

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    if(app.Environment.IsDevelopment()){
    app.MapGet("/api/dev/redis-test", async (
            IDistributedCache cache,
            CancellationToken ct) =>
        {
            const string key = "connection-test";
            const string message = "Redis connection successful";

            await cache.SetStringAsync(
                key,
                message,
                new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow =
                        TimeSpan.FromMinutes(5)
                },
                ct);

            var result = await cache.GetStringAsync(key, ct);

            if (result != message)
            {
                return Results.Problem(
                    statusCode: 503,
                    detail: "Redis verification failed.");
            }

            return Results.Ok(new
            {
                status = "Connected",
                key,
                value = result
            });
        });
    }

    app.MapGet("api/v1/demo/shipping", async Task<IResult> (
        string? scenario, IHttpClientFactory factory, ILoggerFactory loggerFactory, CancellationToken ct
    ) =>
    {
        var logger = loggerFactory.CreateLogger("KodaStore.Shipping");

        using var client = factory.CreateClient("Shipping");
        try
        {
            var path = "/shipping/quote?scenario="
                + Uri.EscapeDataString(scenario ?? "normal");

            using var response = await client.GetAsync(path, ct);

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Shipping returned {StatusCode}", (int)response.StatusCode);

                return Results.Problem(
                    title: "Shipping Unavailable",
                    statusCode: 503);
            }

            var body = await response.Content.ReadAsStringAsync(ct);
            return Results.Content(body, "application/json");
        }
        catch (TimeoutRejectedException)
        {
            logger.LogWarning("Shipping Request Time out");

            return Results.Problem(
                title: "Shipping timeout",
                statusCode: 504
            );
        }
        catch (BrokenCircuitException)
        {
            logger.LogWarning("Shipping circuit breaker is open");

            return Results.Problem(
                title: "Shipping temporarily unavailable",
                statusCode: 503
            );
        }
        catch (HttpRequestException e)
        {
            logger.LogError(e, "Shipping connection failed");
            return Results.Problem(
                title: "Shipping connection failed",
                statusCode: 503);
        }

    }).AllowAnonymous();

    using var scope = app.Services.CreateScope();

    var roleManager = scope.ServiceProvider
        .GetRequiredService<RoleManager<IdentityRole<Guid>>>();

    var userManager = scope.ServiceProvider
        .GetRequiredService<UserManager<AppUser>>();

    var bootstrapAdminEmail = app.Configuration[
        "RoleBootstrap:AdminEmail"];

    // await RoleSeedData.SeedAsync(
    //     roleManager,
    //     userManager,
    //     bootstrapAdminEmail);
    // app.MapOpenApi();
}
else
{
    // app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<RequestTimingMiddleware>();

app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseCors("ReactClient");

app.UseAuthentication();
app.UseAuthorization();

app.UseRateLimiter();

app.MapHealthChecks(
    "/health/live",
    new HealthCheckOptions
    {
        Predicate = _ => false
    }
).AllowAnonymous();

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
}).AllowAnonymous();

app.MapControllers();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}"
);

app.Run();

public partial class Program
{
    
}