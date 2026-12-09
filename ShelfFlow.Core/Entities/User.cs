
using ShelfFlow.Core.Enums;

namespace ShelfFlow.Core.Entities
{


    public class User : BaseEntity

    {
        public required string Email { get; set; }
        public string PasswordHash { get; set; }
        public required string FullName { get; set; }
        public UserRole Role { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
