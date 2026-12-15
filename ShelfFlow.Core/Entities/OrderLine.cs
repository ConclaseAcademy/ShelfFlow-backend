using System;
using System.Collections.Generic;
using System.Text;

namespace ShelfFlow.Core.Entities
{
    public sealed class OrderLine : BaseEntity
    {
        public Guid OrderId { get; set; }
        public CustomerOrder Order { get; set; } = null!;
        public Guid ProductId { get; set; }
        public Product Product { get; set; } = null!;
        public int Quantity { get; set; }
        public long? ConfirmedUnitPriceMinor { get; set; }
    }
}
