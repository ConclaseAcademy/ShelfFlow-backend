//using ShelfFlow.Core.Enums;
//using System;
//using System.Collections.Generic;
//using System.ComponentModel.DataAnnotations;
//using System.Text;

//namespace ShelfFlow.Core.DTOs.Requests
//{
//    public sealed class RegisterStaffRequest
//    {
//        [Required(ErrorMessage = "Full name is required.")]
//        [StringLength(160, MinimumLength = 2)]
//        public string FullName { get; set; } = string.Empty;

//        [Required(ErrorMessage = "Email is required.")]
//        [EmailAddress]
//        [StringLength(256)]
//        public string Email { get; set; } = string.Empty;

//        [Required(ErrorMessage = "Password is required.")]
//        [MinLength(12)]
//        [StringLength(128)]
//        public string Password { get; set; } = string.Empty;

//        // staff can have multiple permissions
//        [MinLength(1, ErrorMessage = "Select at least one permission.")]
//        public List<StaffPermissionType> Permissions { get; set; } = [];
//    }
//}

using ShelfFlow.Core.Enums;
using System.ComponentModel.DataAnnotations;

namespace ShelfFlow.Core.DTOs.Requests
{
    public sealed class RegisterStaffRequest
    {
        [Required(ErrorMessage = "Full name is required.")]
        [StringLength(160, MinimumLength = 2)]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress]
        [StringLength(256)]
        public string Email { get; set; } = string.Empty;

        [MinLength(1, ErrorMessage = "Select at least one permission.")]
        public List<StaffPermissionType> Permissions { get; set; } = [];
    }
}
