using System;

namespace order_management_api.DTOs.Orders;

public class OrderResponse
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public string ShippingAddress { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public decimal TotalAmount { get; set; }
}