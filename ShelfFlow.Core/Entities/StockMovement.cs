using ShelfFlow.Core.Enums;

namespace ShelfFlow.Core.Entities
{
    public sealed class StockMovement : BaseEntity
    {
        public Guid ProductId { get; set; }
        public Product Product { get; set; } = null!;
        public StockMovementType Type { get; set; }
        public int QuantityDelta { get; set; }
        public string Reason { get; set; } = string.Empty;
        public string Reference { get; set; } = string.Empty;
        public Guid? ReversesMovementId { get; set; }
    }
}
