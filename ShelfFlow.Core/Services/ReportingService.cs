using Microsoft.EntityFrameworkCore;
using ShelfFlow.Core.DTOs.Responses;
using ShelfFlow.Core.Enums;
using ShelfFlow.Core.Persistence;

namespace ShelfFlow.Infrastructure.Services;

public sealed class ReportingService(AppDbContext db)
{
    public async Task<DashboardSummary> GetDashboardAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct)
    {
        if (fromUtc >= toUtc) throw new ArgumentException("fromUtc must be earlier than toUtc.");
        var active = db.Products.Where(p => p.Status == ProductStatus.Active);
        var reservedQuery = db.Reservations.Where(r => r.Status == ReservationStatus.Active);
        var stockRows = await active
            .Select(p => new { p.Id, p.OnHandBalance, p.LowStockThreshold })
            .ToListAsync(ct);
        var reserved = await reservedQuery
            .GroupBy(r => r.ProductId)
            .Select(g => new { ProductId = g.Key, Quantity = g.Sum(r => r.Quantity) })
            .ToListAsync(ct);
        var reservedByProduct = reserved.ToDictionary(x => x.ProductId, x => x.Quantity);
        var stock = stockRows.Select(p => new
        {
            p.OnHandBalance,
            p.LowStockThreshold,
            Reserved = reservedByProduct.GetValueOrDefault(p.Id)
        }).ToList();
        var openOrders = await db.Orders.CountAsync(o => o.Status == OrderStatus.Confirmed, ct);
        var fulfilled = await db.Orders.Where(o => o.Status == OrderStatus.Fulfilled &&
            o.FulfilledAtUtc >= fromUtc && o.FulfilledAtUtc < toUtc)
            .Select(o => new { o.Id, o.Lines }).ToListAsync(ct);
        var fulfilledValue = fulfilled.Sum(o => o.Lines.Sum(l => (long)l.Quantity * (l.ConfirmedUnitPriceMinor ?? 0)));
        var exceptionCount = await db.InventoryExceptions.CountAsync(x => x.Status == "Open", ct);
        return new DashboardSummary(
            await active.CountAsync(ct),
            stock.Count(x => x.OnHandBalance - x.Reserved <= x.LowStockThreshold),
            stock.Sum(x => (long)x.OnHandBalance), stock.Sum(x => (long)x.Reserved),
            openOrders, fulfilled.Count, fulfilledValue, exceptionCount, "NGN", fromUtc, toUtc);
    }

    public async Task<OrderHistoryPage> GetOrdersAsync(string? search, string? status,
        DateTime? fromUtc, DateTime? toUtc, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var query = db.Orders.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search)) query = query.Where(o => o.OrderReference.Contains(search) || (o.CustomerReference != null && o.CustomerReference.Contains(search)));
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<OrderStatus>(status, true, out var parsed)) query = query.Where(o => o.Status == parsed);
        if (fromUtc.HasValue) query = query.Where(o => o.CreatedAtUtc >= fromUtc.Value);
        if (toUtc.HasValue) query = query.Where(o => o.CreatedAtUtc < toUtc.Value);
        var count = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(o => o.CreatedAtUtc).Skip((page - 1) * pageSize)
            .Take(pageSize).Select(o => new OrderListItem(o.Id, o.OrderReference, o.Status.ToString(),
                o.CustomerReference, o.Lines.Count, o.Lines.Sum(l => (long)l.Quantity * (l.ConfirmedUnitPriceMinor ?? 0)),
                o.CreatedAtUtc, o.FulfilledAtUtc)).ToListAsync(ct);
        return new OrderHistoryPage(rows, page, pageSize, count);
    }
}