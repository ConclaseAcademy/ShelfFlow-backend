using Microsoft.EntityFrameworkCore;
using ShelfFlow.Core.Entities;
using ShelfFlow.Core.Enums;
using ShelfFlow.Core.Exceptions;
using ShelfFlow.Core.Persistence;
using System;
using System.Collections.Generic;
using System.Text;

namespace ShelfFlow.Core.Services
{
    public sealed class InventoryService(AppDbContext db)
    {
        public async Task ReceiveAsync(Guid productId, int quantity, string reference, Guid actorId, CancellationToken ct)
        {
            if (quantity <= 0) throw new ShelfFlow.Core.Exceptions.ValidationException("Receipt quantity must be greater than zero.");
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var product = await db.Products.FromSqlInterpolated($"SELECT * FROM \"Products\" WHERE \"Id\" = {productId} FOR UPDATE").SingleOrDefaultAsync(ct)
                ?? throw new NotFoundException("Product was not found.");
            if (product.Status != ProductStatus.Active) throw new ConflictException("Archived products cannot receive stock.");
            checked { product.OnHandBalance += quantity; }
            db.StockMovements.Add(new StockMovement { ProductId = productId, Type = StockMovementType.Receipt, QuantityDelta = quantity, Reference = reference, Reason = "Stock receipt", CreatedByUserId = actorId });
            //db.AuditEvents.Add(new AuditEvent { ActorUserId = actorId, Action = "Inventory.Received", TargetType = "Product", TargetId = productId, Outcome = "Succeeded" });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        public async Task AdjustAsync(Guid productId, int delta, string reason, Guid actorId, CancellationToken ct)
        {
            if (delta == 0 || string.IsNullOrWhiteSpace(reason)) throw new ShelfFlow.Core.Exceptions.ValidationException("A non-zero adjustment and reason are required.");
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var product = await db.Products.FromSqlInterpolated($"SELECT * FROM \"Products\" WHERE \"Id\" = {productId} FOR UPDATE").SingleOrDefaultAsync(ct)
                ?? throw new NotFoundException("Product was not found.");
            if (product.Status != ProductStatus.Active) throw new ConflictException("Archived products cannot be adjusted.");
            if (product.OnHandBalance + delta < 0) throw new ConflictException("Adjustment cannot make physical stock negative.");
            checked { product.OnHandBalance += delta; }
            db.StockMovements.Add(new StockMovement { ProductId = productId, Type = StockMovementType.Adjustment, QuantityDelta = delta, Reason = reason, Reference = $"ADJ-{Guid.NewGuid():N}"[..16], CreatedByUserId = actorId });
            var reserved = await db.Reservations.Where(r => r.ProductId == productId && r.Status == ReservationStatus.Active)
                .SumAsync(r => (int?)r.Quantity, ct) ?? 0;
            if (reserved > product.OnHandBalance)
            {
                var openException = await db.InventoryExceptions.AnyAsync(x => x.ProductId == productId && x.Status == "Open", ct);
                if (!openException)
                    db.InventoryExceptions.Add(new InventoryException
                    {
                        ProductId = productId,
                        OnHandAtDetection = product.OnHandBalance,
                        ReservedAtDetection = reserved,
                        CreatedByUserId = actorId
                    });
            }
            else
            {
                // Do not auto-resolve an existing exception; require an owner decision and audit trail.
            }
            //db.AuditEvents.Add(new AuditEvent { ActorUserId = actorId, Action = "Inventory.Adjusted", TargetType = "Product", TargetId = productId, Outcome = "Succeeded", MetadataJson = System.Text.Json.JsonSerializer.Serialize(new { delta, reason, reserved, onHand = product.OnHandBalance }) });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        public async Task<int> GetReservedAsync(Guid productId, CancellationToken ct) => await db.Reservations
            .Where(r => r.ProductId == productId && r.Status == ReservationStatus.Active).SumAsync(r => (int?)r.Quantity, ct) ?? 0;
    }
}
