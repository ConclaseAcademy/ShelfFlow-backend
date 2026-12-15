
namespace ShelfFlow.Core.Entities
{
    public class StaffInvitation : BaseEntity
    {
        public string Email { get; set; } = string.Empty;

        public string FullName { get; set; } = string.Empty;

        public Guid BusinessId { get; set; }

        public Guid InvitedByUserId { get; set; }

        public string TokenHash { get; set; } = string.Empty;

        public DateTime ExpiresAtUtc { get; set; }

        public Guid UserId { get; set; }

        public User User { get; set; } = null!;

        public DateTime? AcceptedAtUtc { get; set; }

        public DateTime? RevokedAtUtc { get; set; }
    }
}
