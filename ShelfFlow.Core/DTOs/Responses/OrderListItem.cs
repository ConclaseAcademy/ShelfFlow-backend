using System;
using System.Collections.Generic;
using System.Text;

namespace ShelfFlow.Core.DTOs.Responses
{
    public sealed record OrderListItem(Guid Id, string OrderReference, string Status,
    string? CustomerReference, int LineCount, long TotalMinor,
    DateTime CreatedAtUtc, DateTime? FulfilledAtUtc);
}
