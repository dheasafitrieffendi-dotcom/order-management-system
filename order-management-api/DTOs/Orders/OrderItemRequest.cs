namespace order_management_api.DTOs.Orders;

public class OrderItemRequest
{
    public int ProductId { get; set; }
    public int Quantity { get; set; }
}
