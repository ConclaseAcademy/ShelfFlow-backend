
using System.Linq;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using Npgsql;

using ShelfFlow.API.Services;
using ShelfFlow.Core.DTOs.Requests;
using ShelfFlow.Core.Entities;
using ShelfFlow.Core.Enums;
using ShelfFlow.Core.Persistence;

namespace ShelfFlow.API.Controllers;

/// <summary>
/// Owner-managed staff account registration.
/// </summary>
[ApiController]
[Route("api/v1/users")]
[Authorize(Roles = nameof(UserRole.Owner))]
public sealed class UsersController(
    AppDbContext db,
    IEmailService emailService,
    IConfiguration configuration,
    IWebHostEnvironment environment
) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(CreateStaffResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> CreateStaff(
        [FromBody] RegisterStaffRequest request,
        CancellationToken cancellationToken)
    {
        // 1. Normalize input.
        var email = request.Email.Trim().ToLowerInvariant();
        var fullName = request.FullName.Trim();

        // 2. Read frontend URL configuration.
        var frontendUrl = configuration["InvitationSettings:FrontendBaseUrl"];

        if (string.IsNullOrWhiteSpace(frontendUrl) &&
            !environment.IsDevelopment())
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new
                {
                    message =
                        "The invitation frontend URL is not configured."
                });
        }

        // 3. Check existing email.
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

        // 4. Get authenticated Owner ID.
        var actorIdValue = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(actorIdValue, out var ownerId))
        {
            return Unauthorized(new
            {
                message =
                    "The authenticated user identity is invalid."
            });
        }

        // 5. Retrieve the Owner's BusinessId.
        // Cast Guid to Guid? so we can detect when no Owner is found.
        var ownerBusinessId = await db.Users
            .AsNoTracking()
            .Where(user =>
                user.Id == ownerId &&
                user.Role == UserRole.Owner)
            .Select(user => (Guid?)user.BusinessId)
            .FirstOrDefaultAsync(cancellationToken);

        // An Owner must belong to a Business before inviting staff.
        if (ownerBusinessId is null ||
            ownerBusinessId == Guid.Empty)
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new
                {
                    message =
                        "The Owner is not connected to a Business. Please configure the Owner's Business first."
                });
        }

        // 6. Validate permissions.
        if (request.Permissions is null ||
            request.Permissions.Count == 0)
        {
            return BadRequest(new
            {
                message = "Select at least one permission."
            });
        }

        if (request.Permissions.Any(
            permission => !Enum.IsDefined(permission)))
        {
            return BadRequest(new
            {
                message =
                    "One or more permissions are invalid."
            });
        }

        if (request.Permissions.Distinct().Count()
            != request.Permissions.Count)
        {
            return BadRequest(new
            {
                message =
                    "Duplicate permissions are not allowed."
            });
        }

        // 7. Create a pending Sales Assistant account.
        var user = new User
        {
            FullName = fullName,
            Email = email,
            PasswordHash = string.Empty,
            Role = UserRole.SalesAssistant,
            IsActive = false,
            CreatedByUserId = ownerId,

            // Connect the new staff account to the Owner's Business.
            BusinessId = ownerBusinessId.Value
        };

        // 8. Generate a secure invitation token.
        var invitationToken = Convert.ToBase64String(
            RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        // Store only the SHA-256 hash.
        var tokenHash = Convert.ToHexString(
            SHA256.HashData(
                Encoding.UTF8.GetBytes(invitationToken)));

        // 9. Create invitation with 24-hour expiry.
        var invitation = new StaffInvitation
        {
            Email = user.Email,
            FullName = user.FullName,

            // Connect invitation to the same Business.
            BusinessId = ownerBusinessId.Value,

            // Record the Owner who sent the invitation.
            InvitedByUserId = ownerId,

            UserId = user.Id,
            User = user,

            TokenHash = tokenHash,
            ExpiresAtUtc = DateTime.UtcNow.AddHours(24)
        };

        // 10. Assign selected permissions.
        foreach (var permission in request.Permissions)
        {
            user.Permissions.Add(new UserPermission
            {
                Permission = permission
            });
        }

        // 11. Add user and invitation to database.
        db.Users.Add(user);
        db.StaffInvitations.Add(invitation);

        // 12. Record audit event.
        // KEPT COMMENTED OUT AS IN THE ORIGINAL CODE.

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
            // Save user, permissions and invitation together.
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

        // 13. Generate invitation URL.
        var invitationLink =
            !string.IsNullOrWhiteSpace(frontendUrl)
                ? $"{frontendUrl.TrimEnd('/')}/accept-invitation?token={Uri.EscapeDataString(invitationToken)}"
                : $"{Request.Scheme}://{Request.Host}/swagger";

        // 14. Send invitation email through Resend.
        try
        {
            await emailService.SendInvitationAsync(
                user.Email,
                user.FullName,
                invitationLink,
                cancellationToken);
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return StatusCode(
                StatusCodes.Status503ServiceUnavailable,
                new
                {
                    message =
                        "The staff account was created, but the invitation email could not be sent. Please retry sending the invitation."
                });
        }

        // 15. Build response.
        var response = new CreateStaffResponse(
            user.Id,
            user.FullName,
            user.Email,
            user.Role.ToString(),
            user.IsActive,
            user.CreatedAtUtc);

        return Created(
            $"/api/v1/users/{user.Id}",
            new
            {
                staff = response,
                invitationSent = true,
                invitationExpiresAtUtc = invitation.ExpiresAtUtc,

                // Expose the raw token ONLY during development.
                invitationToken = environment.IsDevelopment()
                    ? invitationToken
                    : null
            });
    }

    // Handles PostgreSQL unique-constraint violations.
    private static bool IsUniqueConstraintViolation(
        Exception exception)
    {
        for (var current = exception;
             current is not null;
             current = current.InnerException!)
        {
            if (current is PostgresException postgresException &&
                postgresException.SqlState ==
                    PostgresErrorCodes.UniqueViolation)
            {
                return true;
            }

            if (current.InnerException is null)
                break;
        }

        return false;
    }
}

// Staff creation response.
public sealed record CreateStaffResponse(
    Guid Id,
    string FullName,
    string Email,
    string Role,
    bool IsActive,
    DateTime CreatedAtUtc);
