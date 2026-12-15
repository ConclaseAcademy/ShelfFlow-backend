using Microsoft.EntityFrameworkCore;
using ShelfFlow.Core.Exceptions;
using ShelfFlow.Core.Persistence;
using System;
using System.Collections.Generic;
using System.Text;

namespace ShelfFlow.Core.Services
{
    public sealed class InventoryExceptionService(AppDbContext db)
    {
        public async Task ResolveAsync(Guid exceptionId, string note, Guid ownerId, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(note)) throw new ShelfFlow.Core.Exceptions.ValidationException("A resolution note is required.");
            await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
            var exception = await db.InventoryExceptions.SingleOrDefaultAsync(x => x.Id == exceptionId, ct)
                ?? throw new NotFoundException("Inventory exception was not found.");
            if (exception.Status != "Open") throw new ConflictException("This inventory exception has already been resolved.");
            var reserved = await db.Reservations.Where(r => r.ProductId == exception.ProductId && r.Status == ShelfFlow.Core.Enums.ReservationStatus.Active)
                .SumAsync(r => (int?)r.Quantity, ct) ?? 0;
            var onHand = await db.Products.Where(p => p.Id == exception.ProductId).Select(p => p.OnHandBalance).SingleAsync(ct);
            if (reserved > onHand) throw new ConflictException("The exception cannot be resolved while active reservations exceed physical stock. Resolve affected orders first.");
            exception.Status = "Resolved";
            exception.ResolutionNote = note.Trim();
            exception.ResolvedAtUtc = DateTime.UtcNow;
            exception.ResolvedByUserId = ownerId;
            //db.AuditEvents.Add(new AuditEvent { ActorUserId = ownerId, Action = "InventoryException.Resolved", TargetType = "InventoryException", TargetId = exception.Id, Outcome = "Succeeded", MetadataJson = System.Text.Json.JsonSerializer.Serialize(new { note }) });
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        public async Task<IReadOnlyList<object>> GetOpenAsync(CancellationToken ct)
        {
            var rows = await db.InventoryExceptions.AsNoTracking().Where(x => x.Status == "Open")
                .OrderBy(x => x.CreatedAtUtc).Select(x => new {
                    x.Id,
                    x.ProductId,
                    ProductName = x.Product.Name,
                    x.OnHandAtDetection,
                    x.ReservedAtDetection,
                    CurrentOnHand = x.Product.OnHandBalance
                }).ToListAsync(ct);
            var result = new List<object>();
            foreach (var row in rows)
            {
                var orders = await db.Reservations.AsNoTracking()
                    .Where(r => r.ProductId == row.ProductId && r.Status == ShelfFlow.Core.Enums.ReservationStatus.Active
                        && r.OrderLine.Order.Status == ShelfFlow.Core.Enums.OrderStatus.Confirmed)
                    .Select(r => new { r.OrderLine.Order.Id, r.OrderLine.Order.OrderReference }).Distinct().ToListAsync(ct);
                result.Add(new
                {
                    row.Id,
                    row.ProductId,
                    row.ProductName,
                    row.OnHandAtDetection,
                    row.ReservedAtDetection,
                    row.CurrentOnHand,
                    AffectedOrders = orders
                });
            }
            return result;
        }
    }
}
