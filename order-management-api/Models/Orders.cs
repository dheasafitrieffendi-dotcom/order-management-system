namespace order_management_api.Models;

using System;
using System.Collections.Generic;

public class Order
{
    public int Id { get; set; }

    public int CustomerId { get; set; }

    public string ShippingAddress { get; set; } = string.Empty;

    public string Status { get; set; } = "Pending";

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public List<OrderItem> Items { get; set; } = new();
}
