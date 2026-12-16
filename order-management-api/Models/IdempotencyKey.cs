using System;

namespace order_management_api.Models;

public class IdempotencyKey
{
    public int Id { get; set; }

    public string Key { get; set; } = string.Empty;

    public int OrderId { get; set; }

    public DateTime CreatedAt { get; set; }

    public Order? Order { get; set; }
}
