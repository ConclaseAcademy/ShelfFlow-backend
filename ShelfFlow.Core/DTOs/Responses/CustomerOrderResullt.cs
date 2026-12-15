using ShelfFlow.Core.DTOs.Requests;
using System;
using System.Collections.Generic;
using System.Text;

namespace ShelfFlow.Core.DTOs.Responses
{
    public sealed record ConfirmOrderResult(Guid OrderId, string OrderReference, IReadOnlyCollection<PriceChange> PriceChanges);
}
