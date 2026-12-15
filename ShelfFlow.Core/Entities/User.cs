
using ShelfFlow.Core.Enums;

namespace ShelfFlow.Core.Entities
{

  
    public class User : BaseEntity

    {
        public required string Email { get; set; }
        public string PasswordHash { get; set; } = string.Empty;
        public required string FullName { get; set; }

        //Update and add businessId and Business navigation property to User entity.
        public Guid BusinessId { get; set; }
        public Business Business { get; set; } = null!;
        public UserRole Role { get; set; }
        public bool IsActive { get; set; } = true;
        public ICollection<UserPermission> Permissions { get; set; }  = new List<UserPermission>();
    }
}
