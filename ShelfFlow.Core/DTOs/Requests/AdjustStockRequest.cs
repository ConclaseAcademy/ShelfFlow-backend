using System;
using System.Collections.Generic;
using System.Text;

namespace ShelfFlow.Core.DTOs.Requests
{
    public sealed record AdjustStockRequest(int QuantityDelta, string Reason);
}
