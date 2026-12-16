using System.Collections.Generic;
namespace order_management_api.DTOs.Orders;

public class OrderListResponse
{
    public List<OrderResponse> Orders { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalRecords { get; set; }
    public int TotalPages { get; set; }
}
