using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace order_management_api.DTOs.Orders;

public class CancelOrderRequest
{
    public string Reason { get; set; }
}