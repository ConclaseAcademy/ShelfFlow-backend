using System;
using System.Collections.Generic;
using System.Text;

namespace ShelfFlow.Core.DTOs.Responses
{
    public sealed record OrderHistoryPage(IReadOnlyCollection<OrderListItem> Items,
    int Page, int PageSize, int TotalCount);
}
