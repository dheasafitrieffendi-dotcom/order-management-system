
using Microsoft.EntityFrameworkCore;
using order_management_api.Data;
using order_management_api.DTOs.Orders;
using order_management_api.Models;
using order_management_api.Services;

namespace OrderManagement.Tests;

public class UpdateOrderStatusConcurrencyTests
{
    [Fact]
    public async Task UpdateStatus_TwoConcurrentAdmins_OnlyOneShouldSucceed()
    {
        // Arrange
        int orderId;

        await using (var setupContext = TestDatabase.CreateContext())
        {
            await setupContext.Database.ExecuteSqlRawAsync(
                "TRUNCATE TABLE \"IdempotencyKeys\", \"OrderItems\", \"Orders\", \"Products\" RESTART IDENTITY CASCADE"
            );

            var order = new Order
            {
                CustomerId = 701,
                ShippingAddress = "Bandung",
                Status = "Pending",
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            setupContext.Orders.Add(order);
            await setupContext.SaveChangesAsync();

            orderId = order.Id;
        }

        // Act
        async Task<bool> UpdateStatus(string status)
        {
            await using var context = TestDatabase.CreateContext();
            var service = new OrderService(context);

            try
            {
                await service.UpdateOrderStatusAsync(
                    orderId,
                    new UpdateOrderRequest { Status = status },
                    CancellationToken.None
                );

                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        var results = await Task.WhenAll(
            UpdateStatus("Confirmed"),
            UpdateStatus("Confirmed")
        );

        // Assert
        Assert.Equal(1, results.Count(result => result));

        await using var verifyContext = TestDatabase.CreateContext();

        var finalStatus = await verifyContext.Orders
            .Where(o => o.Id == orderId)
            .Select(o => o.Status)
            .SingleAsync();

        Assert.Contains(finalStatus, new[] { "Confirmed", "Cancelled" });
    }
}
