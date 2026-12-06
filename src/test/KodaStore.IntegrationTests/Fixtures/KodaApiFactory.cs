namespace KodaStore.IntegrationTests.Fixtures;

public class KodaApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureTestServices(services =>
        {
            var repositoryMock = new Mock<IOrderRepository>();

            var order = new OrderDetailResponse(1,
            "ORD-TEST-001",
            new DateTimeOffset(2026, 11, 27, 0, 0, 0, TimeSpan.Zero),
            "Pending", 100_000m, new[]
            {
                new OrderItemResponse("P001", "Keyboard", 1, 100_000m, 100_000m)
            });

            // Order ID 1
            repositoryMock.Setup(repository =>
                repository.GetByIdAsync(1, It.IsAny<CancellationToken>()
                )).ReturnsAsync(order);

            // order ID 999
            repositoryMock.Setup(repository =>
                repository.GetByIdAsync(999,
                It.IsAny<CancellationToken>()
            )).ReturnsAsync((OrderDetailResponse?)null);

            // OrderId 5000
            repositoryMock
                .Setup(repository => repository.GetByIdAsync(
                    5000,
                    It.IsAny<CancellationToken>()
                ))
                .ThrowsAsync(
                    new InvalidOperationException(
                        "Simulated repository failure"
                    )
                );

            services.RemoveAll<IOrderRepository>();

            services.AddScoped<IOrderRepository>(
                _ => repositoryMock.Object
            );
        });
    }
}