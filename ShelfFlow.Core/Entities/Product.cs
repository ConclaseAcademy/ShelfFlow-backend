using ShelfFlow.Core.Enums;

namespace ShelfFlow.Core.Entities
{
    public sealed class Product : BaseEntity
    {
        public required string Sku { get; set; }
        public required string Name { get; set; }
        public required string Category { get; set; }
        public long SellingPriceMinor { get; set; }
        public string Currency { get; set; } = "NGN";
        public int LowStockThreshold { get; set; }
        public ProductStatus Status { get; set; } = ProductStatus.Active;
        // Transactionally maintained projection. StockMovement remains the immutable source of truth.
        public int OnHandBalance { get; set; }
        public ICollection<StockMovement> Movements { get; set; } = new List<StockMovement>();
    }

}
