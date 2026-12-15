using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShelfFlow.Core.Entities;
using ShelfFlow.Core.Enums;
using ShelfFlow.Core.Persistence;

namespace ShelfFlow.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ProductsController : ControllerBase
    {
        public AppDbContext db { get; set; }
        public ProductsController(AppDbContext _db)
        {
           
            db = _db;
        }
        [HttpPost, Authorize(Roles = "Owner")]
        public async Task<IActionResult> Create(CreateProductDto request, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(request.Sku) 
                || string.IsNullOrWhiteSpace(request.Name) 
                || string.IsNullOrWhiteSpace(request.Category) 
                || request.SellingPriceMinor <= 0 
                || request.LowStockThreshold < 0 
                || request.OpeningQuantity < 0)
                return BadRequest(
                    new { message = "Valid SKU, name, category, positive price and non-negative quantities are required." });
            var sku = request.Sku.Trim().ToUpperInvariant();
            if (await db.Products.AnyAsync(p => p.Sku == sku, ct)) return Conflict(new { message = "SKU has already been used, including by archived products." });
            var actor = Guid.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value);
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var product = new Product { Sku = sku, Name = request.Name.Trim(), Category = request.Category.Trim(), SellingPriceMinor = request.SellingPriceMinor, LowStockThreshold = request.LowStockThreshold, CreatedByUserId = actor, OnHandBalance = request.OpeningQuantity };
            db.Products.Add(product);
            db.StockMovements.Add(new StockMovement { Product = product, Type = StockMovementType.OpeningStock, QuantityDelta = request.OpeningQuantity, Reason = "Initial opening stock", Reference = $"OPEN-{Guid.NewGuid():N}"[..16], CreatedByUserId = actor });
            //db.AuditEvents.Add(new AuditEvent { ActorUserId = actor, Action = "Product.Created", TargetType = "Product", TargetId = product.Id, Outcome = "Succeeded" });
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
            return CreatedAtAction(nameof(Search), new { search = product.Sku }, new { product.Id, product.Sku, product.Name });
        }
        [HttpGet]
        public async Task<IActionResult> Search([FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
        {
            page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
            var query = db.Products.AsNoTracking().Where(p => p.Status == ProductStatus.Active);
            if (!string.IsNullOrWhiteSpace(search)) query = query.Where(p => p.Name.Contains(search) || p.Sku.Contains(search));
            var total = await query.CountAsync(ct);
            var items = await query.OrderBy(p => p.Name).Skip((page - 1) * pageSize).Take(pageSize)
                .Select(p => new { p.Id, p.Sku, p.Name, p.Category, p.SellingPriceMinor, p.Currency, p.LowStockThreshold, p.OnHandBalance }).ToListAsync(ct);
            var ids = items.Select(x => x.Id).ToArray();
            var reserved = await db.Reservations.Where(r => ids.Contains(r.ProductId) && r.Status == ReservationStatus.Active)
                .GroupBy(r => r.ProductId).Select(g => new { ProductId = g.Key, Quantity = g.Sum(x => x.Quantity) }).ToDictionaryAsync(x => x.ProductId, x => x.Quantity, ct);
            return Ok(new { items = items.Select(p => new { p.Id, p.Sku, p.Name, p.Category, p.SellingPriceMinor, p.Currency, p.LowStockThreshold, OnHand = p.OnHandBalance, Reserved = reserved.GetValueOrDefault(p.Id), Available = p.OnHandBalance - reserved.GetValueOrDefault(p.Id) }), page, pageSize, total, totalPages = (int)Math.Ceiling(total / (double)pageSize) });
        }

    }

    public sealed record CreateProductDto(string Sku, string Name, string Category, long SellingPriceMinor, int LowStockThreshold, int OpeningQuantity);
}
