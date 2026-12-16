using Microsoft.AspNetCore.Mvc;
using order_management_api.DTOs.Orders;
using order_management_api.DTOs.Common;
using order_management_api.Services;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System;
using Microsoft.AspNetCore.Http;

namespace order_management_api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly IOrderService _orderService;

    public OrdersController(IOrderService orderService)
    {
        _orderService = orderService;
    }

    /// <summary>
    /// Creates a new order.
    /// </summary>
    /// <remarks>
    /// Creates an order and deducts product stock.
    /// Requires an Idempotency-Key header to prevent duplicate orders.
    /// </remarks>
    [HttpPost]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CreateOrder(
        [FromHeader(Name = "Idempotency-Key")] string idempotencyKey,
        [FromBody] CreateOrderRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(idempotencyKey))
            {
                return BadRequest(new ErrorResponse
                {
                    Status = StatusCodes.Status400BadRequest,
                    Message = "Idempotency-Key header is required.",
                    CorrelationId = HttpContext.Response.Headers["X-Correlation-ID"].ToString()
                });
            }

            var result = await _orderService.CreateOrderAsync(
                request,
                idempotencyKey,
                cancellationToken
            );

            return CreatedAtAction(
                nameof(GetOrder),
                new { id = result.Id },
                result
            );
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ErrorResponse
            {
                Status = StatusCodes.Status404NotFound,
                Message = ex.Message,
                CorrelationId = HttpContext.Response.Headers["X-Correlation-ID"].ToString()
            });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new ErrorResponse
            {
                Status = StatusCodes.Status409Conflict,
                Message = ex.Message,
                CorrelationId = HttpContext.Response.Headers["X-Correlation-ID"].ToString()
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ErrorResponse
            {
                Status = StatusCodes.Status400BadRequest,
                Message = ex.Message,
                CorrelationId = HttpContext.Response.Headers["X-Correlation-ID"].ToString()
            });
        }
    }

    /// <summary>
    /// Retrieves an order by its ID.
    /// </summary>
    /// <remarks>
    /// Retrieves an order by its ID.
    /// </remarks>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetOrder(int id, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _orderService.GetOrderAsync(id, cancellationToken);
            return Ok(result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ErrorResponse
            {
                Status = StatusCodes.Status404NotFound,
                Message = ex.Message,
                CorrelationId = HttpContext.Response.Headers["X-Correlation-ID"].ToString()
            });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new ErrorResponse
            {
                Status = StatusCodes.Status409Conflict,
                Message = ex.Message,
                CorrelationId = HttpContext.Response.Headers["X-Correlation-ID"].ToString()
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ErrorResponse
            {
                Status = StatusCodes.Status400BadRequest,
                Message = ex.Message,
                CorrelationId = HttpContext.Response.Headers["X-Correlation-ID"].ToString()
            });
        }
    }

    /// <summary>
    /// Lists orders based on filters and pagination.
    /// </summary>
    /// <remarks>
    /// Retrieves a paginated list of orders filtered by status, customer ID, and date range.
    /// </remarks>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ListOrders(
        string? status,int customerId,
        DateTime? startDate,
        DateTime? endDate,
        int page,
        int size,
        CancellationToken cancellationToken)
    {
        try
        {
            status ??= string.Empty;
            customerId = customerId > 0 ? customerId : 0;
            page = page > 0 ? page : 1;
            size = size > 0 ? size : 10;

            var result = await _orderService.ListOrdersAsync(
                status,
                customerId,
                startDate,
                endDate,
                page,
                size,
                cancellationToken
            );

            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ErrorResponse
            {
                Status = StatusCodes.Status400BadRequest,
                Message = ex.Message,
                CorrelationId = HttpContext.Response.Headers["X-Correlation-ID"].ToString()
            });
        }
    }

    /// <summary>
    /// Updates the status of an order.
    /// </summary>
    /// <remarks>
    /// Updates the status of an existing order.
    /// </remarks>
    // Update Order Status
    [HttpPatch("{id}/status")]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> UpdateOrderStatus(
        int id,
        [FromBody] UpdateOrderRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _orderService.UpdateOrderStatusAsync(id, request, cancellationToken);
            return Ok(result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ErrorResponse
            {
                Status = StatusCodes.Status404NotFound,
                Message = ex.Message,
                CorrelationId = HttpContext.Response.Headers["X-Correlation-ID"].ToString()
            });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new ErrorResponse
            {
                Status = StatusCodes.Status409Conflict,
                Message = ex.Message,
                CorrelationId = HttpContext.Response.Headers["X-Correlation-ID"].ToString()
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ErrorResponse
            {
                Status = StatusCodes.Status400BadRequest,
                Message = ex.Message,
                CorrelationId = HttpContext.Response.Headers["X-Correlation-ID"].ToString()
            });
        }
    }

    /// <summary>
    /// Cancels an order.
    /// </summary>
    /// <remarks>
    /// Cancels an existing order.
    /// </remarks>
    [HttpPatch("{id}/cancel")]
    [ProducesResponseType(typeof(OrderResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> CancelOrder(
        int id,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _orderService.CancelOrderAsync(id, cancellationToken);
            return Ok(result);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ErrorResponse
            {
                Status = StatusCodes.Status404NotFound,
                Message = ex.Message,
                CorrelationId = HttpContext.Response.Headers["X-Correlation-ID"].ToString()
            });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new ErrorResponse
            {
                Status = StatusCodes.Status409Conflict,
                Message = ex.Message,
                CorrelationId = HttpContext.Response.Headers["X-Correlation-ID"].ToString()
            });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ErrorResponse
            {
                Status = StatusCodes.Status400BadRequest,
                Message = ex.Message,
                CorrelationId = HttpContext.Response.Headers["X-Correlation-ID"].ToString()
            });
        }
    }
}
