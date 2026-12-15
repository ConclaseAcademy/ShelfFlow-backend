using System;
using System.Collections.Generic;
using System.Text;

using System.ComponentModel.DataAnnotations;

namespace ShelfFlow.Core.DTOs.Requests;

//public class AcceptInvitationRequest
//{
//    [Required]
//    public string Token { get; set; } = string.Empty;

//    [Required(ErrorMessage = "Password is required.")]
//    [MinLength(12)]
//    [StringLength(128)]
//    public string Password { get; set; } = string.Empty;

//}

public sealed class AcceptInvitationRequest
{
    [Required]
    public string Token { get; set; } = string.Empty;

    [Required]
    [MinLength(12)]
    [StringLength(128)]
    public string Password { get; set; } = string.Empty;

    [Required]
    [Compare(
        nameof(Password),
        ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}