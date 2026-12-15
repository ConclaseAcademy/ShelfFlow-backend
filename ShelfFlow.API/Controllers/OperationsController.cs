using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShelfFlow.Core.DTOs.Requests;
using ShelfFlow.Core.Entities;
using ShelfFlow.Core.Services;
using ShelfFlow.Infrastructure.Services;
using System.Security.Claims;

[ApiController, Route("api/v1/operations"), Authorize]
public sealed class OperationsController(ReportingService reporting, InventoryExceptionService exceptions) : ControllerBase
{
    [HttpGet("dashboard"), Authorize(Roles = "Owner")]
    public async Task<IActionResult> Dashboard([FromQuery] DateTime? fromUtc, [FromQuery] DateTime? toUtc, CancellationToken ct)
    {
        var end = toUtc ?? DateTime.UtcNow;
        var start = fromUtc ?? end.Date.AddDays(-29);
        return Ok(await reporting.GetDashboardAsync(start, end, ct));
    }

    [HttpGet("inventory-exceptions"), Authorize(Roles = "Owner")]
    public async Task<IActionResult> OpenExceptions(CancellationToken ct) => Ok(await exceptions.GetOpenAsync(ct));

    [HttpPost("inventory-exceptions/{id:guid}/resolve"), Authorize(Roles = "Owner")]
    public async Task<IActionResult> Resolve(Guid id, ResolveInventoryExceptionRequest request, CancellationToken ct)
    {
        await exceptions.ResolveAsync(id, request.ResolutionNote, Actor(), ct);
        return Ok(new { message = "Inventory exception resolved." });
    }

    private Guid Actor() => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
}