using Npgsql;
using Microsoft.EntityFrameworkCore;
using order_management_api.Data;
using order_management_api.DTOs.Orders;
using order_management_api.Models;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System;
using System.Collections.Generic;

namespace order_management_api.Services;

public class OrderService : IOrderService
{
    private readonly AppDbContext _context;

    public OrderService(AppDbContext context)
    {
        _context = context;
    }

    private static bool IsIdempotencyKeyDuplicate(DbUpdateException ex)
    {
        return ex.InnerException is PostgresException postgresException
            && postgresException.SqlState == PostgresErrorCodes.UniqueViolation
            && postgresException.ConstraintName == "IX_IdempotencyKeys_Key";
    }

    private static OrderResponse MapOrderResponse(Order order)
    {
        return new OrderResponse
        {
            Id = order.Id,
            CustomerId = order.CustomerId,
            ShippingAddress = order.ShippingAddress,
            Status = order.Status,
            CreatedAt = order.CreatedAt,
            TotalAmount = order.Items.Sum(
                item => item.Quantity * item.UnitPrice
            )
        };
    }

    public async Task<OrderResponse> CreateOrderAsync(
        CreateOrderRequest request,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(idempotencyKey))
            throw new ArgumentException("Idempotency key cannot be empty.");

        if (idempotencyKey.Length > 100)
            throw new ArgumentException("Idempotency key cannot exceed 100 characters.");

        if (request.Items == null || !request.Items.Any())
            throw new ArgumentException("Order items cannot be empty.");

        if (request.Items.Any(item => item.ProductId <= 0 || item.Quantity <= 0))
            throw new ArgumentException("Product ID and quantity must be greater than zero.");

        // Check if idempotency key already exists
        var existingKey = await _context.IdempotencyKeys
            .AsNoTracking()
            .Include(k => k.Order)
            .ThenInclude(k => k!.Items)
            .FirstOrDefaultAsync(
                k => k.Key == idempotencyKey,
                cancellationToken
            );

        if (existingKey != null)
           return MapOrderResponse(existingKey.Order!);

        // 1. Group duplicate product IDs
        var requestedItems = request.Items
            .GroupBy(item => item.ProductId)
            .Select(group => new
            {
                ProductId = group.Key,
                Quantity = group.Sum(item => item.Quantity)
            })
            .ToList();

        // 2. Start database transaction
        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            // 3. Load products
            var productIds = requestedItems.Select(item => item.ProductId).ToList();

            var products = await _context.Products
                .Where(product => productIds.Contains(product.Id))
                .ToDictionaryAsync(product => product.Id, cancellationToken);

            if (products.Count != productIds.Count)
                throw new KeyNotFoundException("One or more products were not found.");

            // 4. Deduct stock atomically
            var orderItems = new List<OrderItem>();

            foreach (var item in requestedItems)
            {
                var product = products[item.ProductId];

                var affectedRows = await _context.Products
                    .Where(p => p.Id == item.ProductId &&
                                p.StockQuantity >= item.Quantity)
                    .ExecuteUpdateAsync(
                        setters => setters.SetProperty(
                            p => p.StockQuantity,
                            p => p.StockQuantity - item.Quantity
                        ),
                        cancellationToken
                    );

                if (affectedRows == 0)
                    throw new InvalidOperationException(
                        $"Insufficient stock for product {product.Name}."
                    );

                orderItems.Add(new OrderItem
                {
                    ProductId = product.Id,
                    Quantity = item.Quantity,
                    UnitPrice = product.Price
                });
            }

            // 5. Create order
            var now = DateTime.UtcNow;

            var order = new Order
            {
                CustomerId = request.CustomerId,
                ShippingAddress = request.ShippingAddress,
                Status = "Pending",
                CreatedAt = now,
                UpdatedAt = now,
                Items = orderItems
            };

            _context.Orders.Add(order);
            await _context.SaveChangesAsync(cancellationToken);

            // 6. Save idempotency key
            var keyRecord = new IdempotencyKey
            {
                Key = idempotencyKey,
                OrderId = order.Id,
                CreatedAt = now
            };

            _context.IdempotencyKeys.Add(keyRecord);
            await _context.SaveChangesAsync(cancellationToken);

            // 7. Commit transaction
            await transaction.CommitAsync(cancellationToken);

            return MapOrderResponse(order);
        }
        catch (DbUpdateException ex)
        when (IsIdempotencyKeyDuplicate(ex))
        {
            await transaction.RollbackAsync(cancellationToken);

            // Clear entities left in Added state after the failed save
            _context.ChangeTracker.Clear();

            // Retrieve the order created by the winning request
            var existingOrderId = await _context.IdempotencyKeys
                .AsNoTracking()
                .Where(k => k.Key == idempotencyKey)
                .Select(k => k.OrderId)
                .FirstOrDefaultAsync(cancellationToken);

            if (existingOrderId == 0)
                throw;

            return await GetOrderAsync(existingOrderId, cancellationToken);
        }
    }


    public async Task<OrderResponse> GetOrderAsync(int orderId, CancellationToken cancellationToken)
    {
        var order = await _context.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order == null)
            throw new KeyNotFoundException($"Order with Id {orderId} not found.");

        return new OrderResponse
        {
            Id = order.Id,
            CustomerId = order.CustomerId,
            ShippingAddress = order.ShippingAddress,
            Status = order.Status,
            CreatedAt = order.CreatedAt,
            TotalAmount = order.Items.Sum(item => item.Quantity * item.UnitPrice)
        };
    }


    public async Task<OrderListResponse> ListOrdersAsync(
        string? status,
        int customerId,
        DateTime? startDate,
        DateTime? endDate,
        int page,
        int size,
        CancellationToken cancellationToken)
    {
        // 1. Validasi pagination
        if (page < 1)
            throw new ArgumentException("Page must be greater than zero.");

        if (size < 1)
            throw new ArgumentException("Page size must be greater than zero.");

        // 2. Ambil data order
        var query = _context.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .AsQueryable();

        // 3. Filter status
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(o => o.Status == status);

        // 4. Filter customer
        if (customerId > 0)
            query = query.Where(o => o.CustomerId == customerId);

        // 5. Filter tanggal mulai
        if (startDate.HasValue)
        {
            var start = DateTime.SpecifyKind(
                startDate.Value.Date,
                DateTimeKind.Utc
            );

            query = query.Where(o => o.CreatedAt >= start);
        }

        // 6. Filter tanggal akhir (inklusif)
        if (endDate.HasValue)
        {
            var endExclusive = DateTime.SpecifyKind(
                endDate.Value.Date.AddDays(1),
                DateTimeKind.Utc
            );

            query = query.Where(o => o.CreatedAt < endExclusive);
        }

        // 7. Hitung total data sebelum pagination
        var totalRecords = await query.CountAsync(cancellationToken);

        // 8. Ambil data sesuai halaman
        var orders = await query
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .ToListAsync(cancellationToken);

        // 9. Mapping ke OrderResponse
        var orderResponses = orders.Select(order => new OrderResponse
        {
            Id = order.Id,
            CustomerId = order.CustomerId,
            ShippingAddress = order.ShippingAddress,
            Status = order.Status,
            CreatedAt = order.CreatedAt,
            TotalAmount = order.Items.Sum(
                item => item.Quantity * item.UnitPrice
            )
        }).ToList();

        // 10. Return response
        return new OrderListResponse
        {
            Orders = orderResponses,
            Page = page,
            PageSize = size,
            TotalRecords = totalRecords,
            TotalPages = (int)Math.Ceiling((double)totalRecords / size)
        };
    }

    public async Task<UpdateOrderRequest> UpdateOrderStatusAsync(
        int id,
        UpdateOrderRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Status))
            throw new ArgumentException("Status cannot be empty.");
        var newStatus = request.Status.Trim();

        var currentStatus = await _context.Orders
            .Where(o => o.Id == id)
            .Select(o => o.Status)
            .FirstOrDefaultAsync(cancellationToken);

        if (currentStatus == null)
            throw new KeyNotFoundException(
                $"Order with Id {id} not found."
            );

        var allowedTransitions = new Dictionary<string, string[]>
        {
            { "Pending", new[] { "Confirmed", "Cancelled" } },
            { "Confirmed", new[] { "Shipped", "Cancelled" } },
            { "Shipped", new[] { "Delivered" } },
            { "Delivered", Array.Empty<string>() },
            { "Cancelled", Array.Empty<string>() }
        };

        if (!allowedTransitions.TryGetValue(
            currentStatus, out var allowedStatuses))
        {
            throw new InvalidOperationException(
                $"Unknown current status: {currentStatus}."
            );
        }

        if (!allowedStatuses.Contains(newStatus))
            throw new InvalidOperationException(
                $"Cannot change status from {currentStatus} to {newStatus}."
            );

        var affectedRows = await _context.Orders
            .Where(o => o.Id == id && o.Status == currentStatus)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(o => o.Status, newStatus)
                    .SetProperty(o => o.UpdatedAt, DateTime.UtcNow),
                cancellationToken
            );

        if (affectedRows == 0)
            throw new InvalidOperationException(
                "Order status was modified by another request. Please retry."
            );

        return new UpdateOrderRequest
        {
            Status = newStatus
        };
    }

    public async Task<OrderResponse> CancelOrderAsync(
        int id,
        CancellationToken cancellationToken)
    {
        await using var transaction =
            await _context.Database.BeginTransactionAsync(cancellationToken);
        try{
            // 1. Update status order
            var affectedRows = await _context.Orders
                .Where(o => o.Id == id && (o.Status == "Pending" || o.Status == "Confirmed"))
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(o => o.Status, "Cancelled")
                        .SetProperty(o => o.UpdatedAt, DateTime.UtcNow),
                    cancellationToken
                );

            // 2. Cek affectedRows
            if (affectedRows == 0)
            {
                var orderExists = await _context.Orders
                    .AnyAsync(o => o.Id == id, cancellationToken);

                if (!orderExists)
                    throw new KeyNotFoundException(
                        $"Order with Id {id} not found."
                    );

                throw new InvalidOperationException(
                    "Order cannot be cancelled because its status is not Pending or Confirmed."
                );
            }

            // 3. Ambil orderItems
            var orderItems = await _context.OrderItems
                .Where(item => item.OrderId == id)
                .ToListAsync(cancellationToken);

            // 4. Restore stock for each order item
            foreach (var item in orderItems)
            {
                await _context.Products
                    .Where(product => product.Id == item.ProductId)
                    .ExecuteUpdateAsync(
                        setters => setters.SetProperty(
                            product => product.StockQuantity,
                            product => product.StockQuantity + item.Quantity
                        ),
                        cancellationToken
                    );
            }

            await _context.SaveChangesAsync(cancellationToken);

            // 5. Ambil data order terbaru
            var order = await _context.Orders
                .Where(o => o.Id == id)
                .Select(o => new OrderResponse
                {
                    Id = o.Id,
                    Status = o.Status,
                    CustomerId = o.CustomerId,
                    CreatedAt = o.CreatedAt
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (order == null)
                throw new KeyNotFoundException(
                    $"Order with Id {id} not found."
                );

            // 6. Commit jika semuanya berhasil
            await transaction.CommitAsync(cancellationToken);
            return order;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }
}
