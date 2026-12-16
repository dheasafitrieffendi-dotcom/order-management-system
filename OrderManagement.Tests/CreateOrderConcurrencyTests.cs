
using Microsoft.EntityFrameworkCore;
using order_management_api.DTOs.Orders;
using order_management_api.Models;
using order_management_api.Services;

namespace OrderManagement.Tests;

public class CreateOrderConcurrencyTests
{
    [Fact]
    public async Task CreateOrder_TwoConcurrentOrders_StockShouldNotBeOversold()
    {
        // Arrange
        const int initialStock = 15;
        const int orderQuantity = 10;

        await using (var setupContext = TestDatabase.CreateContext())
        {
            await setupContext.Database.ExecuteSqlRawAsync(
                "TRUNCATE TABLE \"IdempotencyKeys\", \"OrderItems\", \"Orders\", \"Products\" RESTART IDENTITY CASCADE"
            );

            setupContext.Products.Add(new Product
            {
                Name = "Mouse Test",
                StockQuantity = initialStock,
                Price = 150000
            });

            await setupContext.SaveChangesAsync();
        }

        var requestA = new CreateOrderRequest
        {
            CustomerId = 601,
            ShippingAddress = "Bandung",
            Items = new List<OrderItemRequest>
            {
                new() { ProductId = 1, Quantity = orderQuantity }
            }
        };

        var requestB = new CreateOrderRequest
        {
            CustomerId = 602,
            ShippingAddress = "Bandung",
            Items = new List<OrderItemRequest>
            {
                new() { ProductId = 1, Quantity = orderQuantity }
            }
        };

        // Act
        async Task<bool> ExecuteOrder(
            CreateOrderRequest request,
            string key)
        {
            await using var context = TestDatabase.CreateContext();
            var service = new OrderService(context);

            try
            {
                await service.CreateOrderAsync(request, key);
                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        var results = await Task.WhenAll(
            ExecuteOrder(requestA, "stock-test-A"),
            ExecuteOrder(requestB, "stock-test-B")
        );

        // Assert
        Assert.Equal(1, results.Count(result => result));

        await using var verifyContext = TestDatabase.CreateContext();

        var finalStock = await verifyContext.Products
            .Where(p => p.Id == 1)
            .Select(p => p.StockQuantity)
            .SingleAsync();

        Assert.Equal(5, finalStock);

        var totalOrders = await verifyContext.Orders.CountAsync();

        Assert.Equal(1, totalOrders);
    }
}
