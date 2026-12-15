using System;
using System.Collections.Generic;
using System.Text;

namespace ShelfFlow.Core.DTOs.Responses
{
    public sealed record DashboardSummary(
    int ActiveProducts, int LowStockProducts, long UnitsOnHand, long UnitsReserved,
    int OpenConfirmedOrders, int FulfilledOrders, long FulfilledOrderValueMinor,
    int OpenInventoryExceptions, string Currency, DateTime FromUtc, DateTime ToUtc);
}
