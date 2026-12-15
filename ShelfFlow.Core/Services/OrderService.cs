using Microsoft.EntityFrameworkCore;
using ShelfFlow.Core.DTOs.Requests;
using ShelfFlow.Core.DTOs.Responses;
using ShelfFlow.Core.Entities;
using ShelfFlow.Core.Enums;
using ShelfFlow.Core.Exceptions;
using ShelfFlow.Core.Persistence;

namespace ShelfFlow.Infrastructure.Services;

public sealed class OrderService(AppDbContext db)
{
    public async Task<CustomerOrder> CreateDraftAsync(CreateOrderRequest request, Guid actorId, CancellationToken ct)
    {
        if (request.Lines.Count == 0) throw new ShelfFlow.Core.Exceptions.ValidationException("An order must contain at least one line.");
        if (request.Lines.Any(x => x.Quantity <= 0)) throw new ShelfFlow.Core.Exceptions.ValidationException("Line quantities must be positive whole numbers.");
        if (request.Lines.GroupBy(x => x.ProductId).Any(g => g.Count() > 1)) throw new ShelfFlow.Core.Exceptions.ValidationException("Duplicate product lines are not allowed.");
        var ids = request.Lines.Select(x => x.ProductId).ToArray();
        var products = await db.Products.Where(p => ids.Contains(p.Id) && p.Status == ProductStatus.Active).ToDictionaryAsync(p => p.Id, ct);
        if (products.Count != ids.Length) throw new ConflictException("One or more products do not exist or are archived.");
        var order = new CustomerOrder { OrderReference = $"SF-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid():N}"[..21].ToUpperInvariant(), CustomerReference = request.CustomerReference, CreatedByUserId = actorId };
        foreach (var line in request.Lines) order.Lines.Add(new OrderLine { ProductId = line.ProductId, Quantity = line.Quantity, ConfirmedUnitPriceMinor = products[line.ProductId].SellingPriceMinor });
        db.Orders.Add(order);
        //db.AuditEvents.Add(new AuditEvent { ActorUserId = actorId, Action = "Order.DraftCreated", TargetType = "Order", TargetId = order.Id, Outcome = "Succeeded" });
        await db.SaveChangesAsync(ct);
        return order;
    }

    public async Task<ConfirmOrderResult> ConfirmAsync(Guid orderId, bool acknowledgePriceChanges, Guid actorId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var order = await db.Orders.Include(o => o.Lines).ThenInclude(l => l.Product).SingleOrDefaultAsync(o => o.Id == orderId, ct)
            ?? throw new NotFoundException("Order was not found.");
        if (order.Status != OrderStatus.Draft) throw new ConflictException("Only draft orders can be confirmed.");
        var changes = order.Lines.Where(l => l.ConfirmedUnitPriceMinor != l.Product.SellingPriceMinor)
            .Select(l => new PriceChange(l.ProductId, l.Product.Name, l.ConfirmedUnitPriceMinor ?? 0, l.Product.SellingPriceMinor)).ToArray();
        if (changes.Length > 0 && !acknowledgePriceChanges) return new ConfirmOrderResult(order.Id, order.OrderReference, changes);

        // Lock all involved product rows in deterministic order to prevent two orders reserving the final unit.
        var productIds = order.Lines.Select(l => l.ProductId).Distinct().OrderBy(x => x).ToArray();
        foreach (var id in productIds)
        {
            var locked = await db.Products.FromSqlInterpolated($"SELECT * FROM \"Products\" WHERE \"Id\" = {id} FOR UPDATE").SingleAsync(ct);
            var requested = order.Lines.Where(l => l.ProductId == id).Sum(l => l.Quantity);
            var reserved = await db.Reservations.Where(r => r.ProductId == id && r.Status == ReservationStatus.Active).SumAsync(r => (int?)r.Quantity, ct) ?? 0;
            if (locked.OnHandBalance - reserved < requested) throw new ConflictException($"Insufficient available stock for {locked.Name}. Available: {locked.OnHandBalance - reserved}; requested: {requested}.");
            if (changes.Any(c => c.ProductId == id)) foreach (var line in order.Lines.Where(l => l.ProductId == id)) line.ConfirmedUnitPriceMinor = locked.SellingPriceMinor;
        }
        foreach (var line in order.Lines)
            db.Reservations.Add(new Reservation { OrderLineId = line.Id, ProductId = line.ProductId, Quantity = line.Quantity, CreatedByUserId = actorId });
        order.Status = OrderStatus.Confirmed;
        order.ConfirmedAtUtc = DateTime.UtcNow;
        order.UpdatedByUserId = actorId;
        order.UpdatedAtUtc = DateTime.UtcNow;
        //db.AuditEvents.Add(new AuditEvent { ActorUserId = actorId, Action = "Order.Confirmed", TargetType = "Order", TargetId = order.Id, Outcome = "Succeeded" });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new ConfirmOrderResult(order.Id, order.OrderReference, changes);
    }

    public async Task FulfilAsync(Guid orderId, Guid actorId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var order = await db.Orders.Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == orderId, ct) ?? throw new NotFoundException("Order was not found.");
        if (order.Status != OrderStatus.Confirmed) throw new ConflictException("Only confirmed orders can be fulfilled.");
        foreach (var id in order.Lines.Select(l => l.ProductId).Distinct().OrderBy(x => x))
        {
            var product = await db.Products.FromSqlInterpolated($"SELECT * FROM \"Products\" WHERE \"Id\" = {id} FOR UPDATE").SingleAsync(ct);
            var quantity = order.Lines.Where(l => l.ProductId == id).Sum(l => l.Quantity);
            if (product.OnHandBalance < quantity) throw new ConflictException("Physical stock is insufficient to fulfil this order. Resolve the inventory exception first.");
            product.OnHandBalance -= quantity;
            db.StockMovements.Add(new StockMovement { ProductId = id, Type = StockMovementType.Fulfilment, QuantityDelta = -quantity, Reference = order.OrderReference, Reason = "Order fulfilment", CreatedByUserId = actorId });
        }
        var reservations = await db.Reservations.Where(r => r.OrderLine.OrderId == orderId && r.Status == ReservationStatus.Active).ToListAsync(ct);
        foreach (var reservation in reservations) { reservation.Status = ReservationStatus.Consumed; reservation.ReleasedAtUtc = DateTime.UtcNow; }
        order.Status = OrderStatus.Fulfilled; order.FulfilledAtUtc = DateTime.UtcNow; order.UpdatedByUserId = actorId;
        //db.AuditEvents.Add(new AuditEvent { ActorUserId = actorId, Action = "Order.Fulfilled", TargetType = "Order", TargetId = order.Id, Outcome = "Succeeded" });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }

    public async Task CancelAsync(Guid orderId, string reason, Guid actorId, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new ShelfFlow.Core.Exceptions.ValidationException("Cancellation reason is required.");
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var order = await db.Orders.SingleOrDefaultAsync(o => o.Id == orderId, ct) ?? throw new NotFoundException("Order was not found.");
        if (order.Status is not (OrderStatus.Draft or OrderStatus.Confirmed)) throw new ConflictException("Only draft or confirmed orders can be cancelled.");
        if (order.Status == OrderStatus.Confirmed)
        {
            var reservations = await db.Reservations.Where(r => r.OrderLine.OrderId == orderId && r.Status == ReservationStatus.Active).ToListAsync(ct);
            foreach (var r in reservations) { r.Status = ReservationStatus.Released; r.ReleasedAtUtc = DateTime.UtcNow; }
        }
        order.Status = OrderStatus.Cancelled; order.CancellationReason = reason; order.UpdatedByUserId = actorId;
        //db.AuditEvents.Add(new AuditEvent { ActorUserId = actorId, Action = "Order.Cancelled", TargetType = "Order", TargetId = order.Id, Outcome = "Succeeded", MetadataJson = System.Text.Json.JsonSerializer.Serialize(new { reason }) });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
}