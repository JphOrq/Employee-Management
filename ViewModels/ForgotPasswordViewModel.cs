using System.ComponentModel.DataAnnotations;

namespace EmployeeManagement.ViewModels;

public class ForgotPasswordViewModel
{
    [Required, StringLength(256)]
    [Display(Name = "Username")]
    public string UserName { get; set; }
}
