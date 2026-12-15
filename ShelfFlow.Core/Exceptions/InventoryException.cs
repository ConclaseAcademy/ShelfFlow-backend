using ShelfFlow.Core.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace ShelfFlow.Core.Exceptions
{
    public sealed class InventoryException : BaseEntity
    {
        public Guid ProductId { get; set; }
        public Product Product { get; set; } = null!;
        public int OnHandAtDetection { get; set; }
        public int ReservedAtDetection { get; set; }
        public string Status { get; set; } = "Open"; // Open, Resolved
        public string? ResolutionNote { get; set; }
        public DateTime? ResolvedAtUtc { get; set; }
        public Guid? ResolvedByUserId { get; set; }
    }
}
