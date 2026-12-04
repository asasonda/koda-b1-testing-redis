using KodaStore.Application.Repositories;
using Microsoft.Extensions.Logging.Abstractions;
using KodaStore.Application.Services;
using Moq;
using KodaStore.Application.DTOs;

namespace KodaStore.UnitTests.Application;

public class OrderServiceTests
{
    private readonly Mock<IOrderRepository> _repoMock;
    private readonly OrderService _service;

    public OrderServiceTests()
    {
        _repoMock = new Mock<IOrderRepository>();
        _service = new OrderService(
            _repoMock.Object, NullLogger<OrderService>.Instance
        );
    }

    [Fact]
    public async Task GetByIdAsync_WhenOrderNotFound_ShouldReturnNull()
    {
        // Arrage = data awal
        long orderId = 999;
        _repoMock.Setup(repo => repo.GetByIdAsync(orderId, It.IsAny<CancellationToken>())).ReturnsAsync((OrderDetailResponse?) null);

        // Act => behavior/aksi
        var result = await _service.GetByIdAsync(orderId, CancellationToken.None);

        // Assert
        Assert.Null(result);
        _repoMock.Verify(repo => repo.GetByIdAsync(orderId, It.IsAny<CancellationToken>()), Times.Once());
    }

    // [Fact]
    // public async Task GetByIdAsync_WhenOrderExist_ShouldReturnOrder()
    // {
    //     // Arrage
    //     long orderId = 1;
    //     var expected = new OrderDetailResponse(orderId, "ORD-TEST-001", new DateTimeOffset(2026, 11, 27, 0,0,0, TimeSpan.Zero), "Pending", 100_100m, new[]
    //     {
    //        new OrderItemResponse(
    //         "P001",
    //         "Keyboard",
    //         1,
    //         100_000m,
    //         100_000m
    //        )
    //     });
    //     _repoMock.Setup
    // }
}