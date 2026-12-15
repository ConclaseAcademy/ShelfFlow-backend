using ShelfFlow.Core.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace ShelfFlow.Core.Entities
{
    public sealed class CustomerOrder : BaseEntity
    {
        public required string OrderReference { get; set; }
        public OrderStatus Status { get; set; } = OrderStatus.Draft;
        public string? CustomerReference { get; set; }
        public string? CancellationReason { get; set; }
        public DateTime? ConfirmedAtUtc { get; set; }
        public DateTime? FulfilledAtUtc { get; set; }
        public ICollection<OrderLine> Lines { get; set; } = new List<OrderLine>();
    }
}
