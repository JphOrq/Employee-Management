using System.ComponentModel.DataAnnotations;

namespace EmployeeManagement.ViewModels;

public class ResetPasswordViewModel
{
    [Required, MinLength(8)]
    [DataType(DataType.Password)]
    [Display(Name = "New password")]
    public string Password { get; set; }

    [Required]
    [DataType(DataType.Password)]
    [Display(Name = "Confirm new password")]
    [Compare(nameof(Password), ErrorMessage = "The passwords don't match. Enter your new password again.")]
    public string ConfirmPassword { get; set; }
}
