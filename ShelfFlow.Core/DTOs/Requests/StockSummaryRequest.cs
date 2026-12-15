using System;
using System.Collections.Generic;
using System.Text;

namespace ShelfFlow.Core.DTOs.Requests
{
    public sealed record StockSummary(Guid ProductId, int OnHand, int Reserved, int Available, bool IsLowStock, bool HasInventoryException);
}
