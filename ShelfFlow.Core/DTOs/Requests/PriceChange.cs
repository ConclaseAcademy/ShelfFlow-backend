using System;
using System.Collections.Generic;
using System.Text;

namespace ShelfFlow.Core.DTOs.Requests
{
    public sealed record PriceChange(Guid ProductId, string ProductName, long DraftPriceMinor, long CurrentPriceMinor);
}
