using System;
using System.Collections.Generic;
using System.Text;

using ShelfFlow.Core.Enums;

namespace ShelfFlow.Core.Entities
{
    public sealed class UserPermission : BaseEntity
    {
        public Guid UserId { get; set; }
        public User User { get; set; } = null!;

        public StaffPermissionType Permission { get; set; }
    }
}
