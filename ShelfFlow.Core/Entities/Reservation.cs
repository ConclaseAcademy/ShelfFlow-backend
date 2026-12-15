using ShelfFlow.Core.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace ShelfFlow.Core.Entities
{
   public sealed class Reservation : BaseEntity
{
    public Guid OrderLineId { get; set; }
    public OrderLine OrderLine { get; set; } = null!;
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
    public ReservationStatus Status { get; set; } = ReservationStatus.Active;
    public DateTime? ReleasedAtUtc { get; set; }
}
}
