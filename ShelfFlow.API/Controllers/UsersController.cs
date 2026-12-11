using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ShelfFlow.Core.DTOs.Requests;

//using ShelfFlow.Core.Contracts;
using ShelfFlow.Core.Entities;
using ShelfFlow.Core.Enums;
using ShelfFlow.Core.Persistence;
//using ShelfFlow.Infrastructure.Persistence;
using System.Security.Claims;

namespace ShelfFlow.API.Controllers;

/// <summary>
/// Owner-managed staff account registration.
/// </summary>
[ApiController]
[Route("api/v1/users")]
//[Authorize(Roles = nameof(UserRole.Owner))]
public sealed class UsersController(
       AppDbContext db,
    IPasswordHasher<User> passwordHasher
) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(
        typeof(CreateStaffResponse),
        StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateStaff([FromBody] RegisterStaffRequest request,CancellationToken cancellationToken)
    {
        // 1. Normalize input.
        var email = request.Email
            .Trim()
            .ToLowerInvariant();

        var fullName = request.FullName.Trim();

        // 2. Check existing email.
        var emailExists = await db.Users
            .AsNoTracking()
            .AnyAsync(
                user => user.Email == email,
                cancellationToken);

        if (emailExists)
        {
            return Conflict(new
            {
                message =
                    "A user with this email address already exists."
            });
        }

        // 3. Get authenticated Owner ID.
        var actorIdValue = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(actorIdValue, out var ownerId))
        {
            return Unauthorized(new
            {
                message = "The authenticated user identity is invalid."
            });
        }

        // 4. Create the user.
        var user = new User
        {
            FullName = fullName,
            Email = email,
            PasswordHash = string.Empty,

            // Never accept a role from the registration request.
            Role = UserRole.SalesAssistant,

            IsActive = true,
            CreatedByUserId = ownerId
        };

        // 5. Hash password.
        user.PasswordHash = passwordHasher.HashPassword(
            user,
            request.Password);

        // 6. Add user.
        db.Users.Add(user);

        // 7. Record audit event.
        //db.AuditEvents.Add(new AuditEvent
        //{
        //    ActorUserId = ownerId,
        //    Action = "USER_CREATED",
        //    TargetType = "User",
        //    TargetId = user.Id,
        //    Outcome = "Success",

        //    MetadataJson =
        //        System.Text.Json.JsonSerializer.Serialize(new
        //        {
        //            user.Email,
        //            Role = user.Role.ToString()
        //        })
        //});

        try
        {
            // User and audit event are saved atomically.
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception)
            when (IsUniqueConstraintViolation(exception))
        {
            return Conflict(new
            {
                message =
                    "A user with this email address already exists."
            });
        }

        // 8. Return response.
        var response = new CreateStaffResponse(
            user.Id,
            user.FullName,
            user.Email,
            user.Role.ToString(),
            user.IsActive,
            user.CreatedAtUtc);

        return Created(
            $"/api/v1/users/{user.Id}",
            response);
    }

    private static bool IsUniqueConstraintViolation(
        Exception exception)
    {
        for (var current = exception;
             current is not null;
             current = current.InnerException!)
        {
            if (current is SqlException sqlException &&
                (sqlException.Number == 2601 ||
                 sqlException.Number == 2627))
            {
                return true;
            }

            if (current.InnerException is null)
                break;
        }

        return false;
    }
}

public sealed record CreateStaffResponse(
    Guid Id,
    string FullName,
    string Email,
    string Role,
    bool IsActive,
    DateTime CreatedAtUtc);