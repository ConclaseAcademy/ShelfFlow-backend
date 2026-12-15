using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShelfFlow.Core.DTOs.Requests;
using ShelfFlow.Core.Persistence;
using ShelfFlow.Infrastructure.Services;

namespace ShelfFlow.API.Controllers;

[ApiController, Route("api/v1/orders"), Authorize]
public sealed class OrdersController(AppDbContext db, OrderService orders, ReportingService reporting, FulfilmentCorrectionService corrections) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(CreateOrderRequest request, CancellationToken ct)
    {
        var order = await orders.CreateDraftAsync(request, Actor(), ct);
        return CreatedAtAction(nameof(Get), new { id = order.Id }, new { order.Id, order.OrderReference, order.Status });
    }
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? search, [FromQuery] string? status,
        [FromQuery] DateTime? fromUtc, [FromQuery] DateTime? toUtc, [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20, CancellationToken ct = default)
        => Ok(await reporting.GetOrdersAsync(search, status, fromUtc, toUtc, page, pageSize, ct));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var order = await db.Orders.AsNoTracking().Include(x => x.Lines).ThenInclude(x => x.Product).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (order is null) return NotFound();
        return Ok(new
        {
            order.Id,
            order.OrderReference,
            order.Status,
            order.CustomerReference,
            order.CreatedAtUtc,
            order.ConfirmedAtUtc,
            order.FulfilledAtUtc,
            order.CancellationReason,
            lines = order.Lines.Select(l => new { l.ProductId, l.Product.Sku, l.Product.Name, l.Quantity, UnitPriceMinor = l.ConfirmedUnitPriceMinor, LineTotalMinor = l.ConfirmedUnitPriceMinor * l.Quantity })
        });
    }
    [HttpPost("{id:guid}/confirm")]
    public async Task<IActionResult> Confirm(Guid id, ConfirmOrderRequest request, CancellationToken ct)
    {
        var result = await orders.ConfirmAsync(id, request.AcknowledgePriceChanges, Actor(), ct);
        if (result.PriceChanges.Count > 0 && !request.AcknowledgePriceChanges) return Conflict(new { code = "PRICE_CHANGED", message = "Product prices changed after this draft was created. Acknowledge the revised prices to continue.", changes = result.PriceChanges });
        return Ok(result);
    }
    [HttpPost("{id:guid}/fulfil")]
    public async Task<IActionResult> Fulfil(Guid id, CancellationToken ct) { await orders.FulfilAsync(id, Actor(), ct); return Ok(new { message = "Order fulfilled." }); }
    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancelOrderRequest request, CancellationToken ct) { await orders.CancelAsync(id, request.Reason, Actor(), ct); return Ok(new { message = "Order cancelled." }); }
    [HttpPost("{id:guid}/correct-fulfilment"), Authorize(Roles = "Owner")]
    public async Task<IActionResult> CorrectFulfilment(Guid id, CorrectFulfilmentRequest request, CancellationToken ct)
    {
        await corrections.CorrectAsync(id, request.Reason, request.GoodsLeftPremises, Actor(), ct);
        return Ok(new
        {
            message = request.GoodsLeftPremises
            ? "Correction recorded. Stock was not restored because goods left the premises."
            : "Correction recorded and stock restored through reversing movements."
        });
    }

    private Guid Actor() => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}