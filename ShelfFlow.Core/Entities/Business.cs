using System;
using System.Collections.Generic;
using System.Text;

namespace ShelfFlow.Core.Entities
{
    public sealed class Business : BaseEntity
    {
        public required string Name { get; set; }

        public ICollection<User> Users { get; set; }
            = new List<User>();
    }
}