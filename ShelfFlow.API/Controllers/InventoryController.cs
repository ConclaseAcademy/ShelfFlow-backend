using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShelfFlow.Core.DTOs.Requests;
using ShelfFlow.Core.Entities;
using ShelfFlow.Core.Persistence;
using ShelfFlow.Core.Services;
using System.Security.Claims;

[ApiController, Route("api/v1/inventory"), Authorize]
public sealed class InventoryController(AppDbContext db, InventoryService inventory) : ControllerBase
{
    [HttpGet("{productId:guid}/summary")]
    public async Task<IActionResult> Summary(Guid productId, CancellationToken ct)
    {
        var p = await db.Products.AsNoTracking().SingleOrDefaultAsync(x => x.Id == productId, ct);
        if (p is null) return NotFound();
        var reserved = await inventory.GetReservedAsync(productId, ct);
        var exception = reserved > p.OnHandBalance;
        var available = p.OnHandBalance - reserved;
        return Ok(new StockSummary(p.Id, p.OnHandBalance, reserved, available, available <= p.LowStockThreshold, exception));
    }

    [HttpPost("{productId:guid}/receipts"), Authorize(Roles = "Owner")]
    public async Task<IActionResult> Receive(Guid productId, ReceiveStockRequest request, CancellationToken ct)
    {
        await inventory.ReceiveAsync(productId, request.Quantity, request.Reference, Actor(), ct);
        return Ok(new { message = "Stock receipt recorded." });
    }
     
    [HttpPost("{productId:guid}/adjustments"), Authorize(Roles = "Owner")]
    public async Task<IActionResult> Adjust(Guid productId, AdjustStockRequest request, CancellationToken ct)
    {
        await inventory.AdjustAsync(productId, request.QuantityDelta, request.Reason, Actor(), ct);
        return Ok(new { message = "Stock adjustment recorded." });
    }

    [HttpGet("{productId:guid}/movements")]
    public async Task<IActionResult> Movements(Guid productId, CancellationToken ct)
    {
        var items = await db.StockMovements.AsNoTracking().Where(x => x.ProductId == productId).OrderByDescending(x => x.CreatedAtUtc)
            .Select(x => new { x.Id, x.Type, x.QuantityDelta, x.Reason, x.Reference, x.CreatedAtUtc, x.CreatedByUserId }).ToListAsync(ct);
        return Ok(items);
    }
    private Guid Actor() => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}