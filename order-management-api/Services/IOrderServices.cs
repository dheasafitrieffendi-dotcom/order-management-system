
using order_management_api.DTOs.Orders;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace order_management_api.Services;

public interface IOrderService
{
    Task<OrderResponse> CreateOrderAsync(
        CreateOrderRequest request,
        string idempotencyKey,
        CancellationToken cancellationToken = default
    );

    Task<OrderResponse> GetOrderAsync(
        int orderId,
        CancellationToken cancellationToken = default
    );

    Task<OrderListResponse> ListOrdersAsync(
        string? status,
        int customerId,
        DateTime? startDate,
        DateTime? endDate,
        int page,
        int size,
        CancellationToken cancellationToken = default
    );
    Task<UpdateOrderRequest> UpdateOrderStatusAsync(
        int id,
        UpdateOrderRequest request,
        CancellationToken cancellationToken = default
    );
    Task<OrderResponse> CancelOrderAsync(
        int id,
        CancellationToken cancellationToken = default
    );
}
