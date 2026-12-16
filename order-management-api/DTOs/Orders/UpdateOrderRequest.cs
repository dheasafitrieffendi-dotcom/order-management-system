using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace order_management_api.DTOs.Orders;

public class UpdateOrderRequest
{
    public string Status { get; set; } = string.Empty;
}