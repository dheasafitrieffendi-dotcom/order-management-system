
using System;
using System.Collections.Generic;
namespace order_management_api.DTOs.Orders;
public class CreateOrderRequest
{
    // Add properties for the order request here
    public int CustomerId { get; set; }
    public string ShippingAddress { get; set; } = string.Empty;
    public List<OrderItemRequest> Items { get; set; } = new List<OrderItemRequest>();
}