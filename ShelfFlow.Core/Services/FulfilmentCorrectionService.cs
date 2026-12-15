using Microsoft.EntityFrameworkCore;
using ShelfFlow.Core.Entities;
using ShelfFlow.Core.Enums;
using ShelfFlow.Core.Exceptions;
using ShelfFlow.Core.Persistence;

public sealed class FulfilmentCorrectionService(AppDbContext db)
{
    public async Task CorrectAsync(Guid orderId, string reason, bool goodsLeftPremises, Guid ownerId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new ShelfFlow.Core.Exceptions.ValidationException("Correction reason is required.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var order = await db.Orders.Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == orderId, ct)
            ?? throw new NotFoundException("Order was not found.");
        if (order.Status != OrderStatus.Fulfilled) throw new ConflictException("Only fulfilled orders can be corrected.");
        //if (await db.AuditEvents.AnyAsync(a => a.TargetType == "Order" && a.TargetId == orderId && a.Action == "Order.FulfilmentCorrected", ct))
        //    throw new ConflictException("This fulfilment has already been corrected.");
        var original = await db.StockMovements.Where(m => m.Reference == order.OrderReference && m.Type == StockMovementType.Fulfilment)
            .OrderBy(m => m.ProductId).ToListAsync(ct);
        if (original.Count == 0) throw new ConflictException("No original fulfilment movements were found; manual reconciliation is required.");
        if (await db.StockMovements.AnyAsync(m => m.Type == StockMovementType.Reversal && m.Reference == $"CORRECTION:{order.OrderReference}", ct))
            throw new ConflictException("This fulfilment has already been corrected.");
        if (!goodsLeftPremises)
        {
            foreach (var movement in original)
            {
                var product = await db.Products.FromSqlInterpolated($"SELECT * FROM \"Products\" WHERE \"Id\" = {movement.ProductId} FOR UPDATE").SingleAsync(ct);
                product.OnHandBalance = checked(product.OnHandBalance + -movement.QuantityDelta);
                db.StockMovements.Add(new StockMovement
                {
                    ProductId = product.Id,
                    Type = StockMovementType.Reversal,
                    QuantityDelta = -movement.QuantityDelta,
                    Reason = reason.Trim(),
                    Reference = $"CORRECTION:{order.OrderReference}",
                    ReversesMovementId = movement.Id,
                    CreatedByUserId = ownerId
                });
            }
        }
        //db.AuditEvents.Add(new AuditEvent
        //{
        //    ActorUserId = ownerId,
        //    Action = "Order.FulfilmentCorrected",
        //    TargetType = "Order",
        //    TargetId = order.Id,
        //    Outcome = "Succeeded",
        //    MetadataJson = System.Text.Json.JsonSerializer.Serialize(new { reason, goodsLeftPremises, stockRestored = !goodsLeftPremises })
        //});
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}