using System.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using ShelfFlow.Core.Entities;
using ShelfFlow.Core.Persistence;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace ShelfFlow.API.Controllers
{
    [ApiController, Route("api/v1/auth")]
    public sealed class AuthController(AppDbContext db, IConfiguration config, IPasswordHasher<User> hasher) : ControllerBase
    {
        [HttpPost("login")]
        public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
        {
            var email = request.Email.Trim().ToLowerInvariant();
            var user = await db.Users
                .Include(x => x.Permissions)
                .SingleOrDefaultAsync(
                    x => x.Email == email && x.IsActive,
                    ct); if (user is null ||
                hasher.VerifyHashedPassword(
                    user,
                    user.PasswordHash,
                    request.Password) == PasswordVerificationResult.Failed)
                return Unauthorized(new
                { message = "Invalid email or password." });
            var key = config["Jwt:SigningKey"] ?? throw new InvalidOperationException("JWT signing key is not configured.");

            var claims = new List<Claim>
{
    new Claim(
        ClaimTypes.NameIdentifier,
        user.Id.ToString()),

    new Claim(
        ClaimTypes.Email,
        user.Email),

    new Claim(
        ClaimTypes.Name,
        user.FullName),

    new Claim(
        ClaimTypes.Role,
        user.Role.ToString())
};

            // Add assigned permissions to the JWT.
            foreach (var permission in user.Permissions)
            {
                claims.Add(new Claim(
                    "permission",
                    permission.Permission.ToString()));
            }
            var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256);
            var expires = DateTime.UtcNow.AddMinutes(15);
            var token = new JwtSecurityToken(config["Jwt:Issuer"], config["Jwt:Audience"], claims, expires: expires, signingCredentials: credentials);
            return Ok(new
            {
                accessToken = new JwtSecurityTokenHandler().WriteToken(token),
                expiresAtUtc = expires,

                user = new
                {
                    user.Id,
                    user.Email,
                    user.FullName,
                    role = user.Role.ToString(),

                    // Return assigned permissions.
                    permissions = user.Permissions
                        .Select(p => p.Permission.ToString())
                        .ToList()
                }
            });
        }
    }
    public sealed record LoginRequest(string Email, string Password);
}
