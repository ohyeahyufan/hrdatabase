using System.ComponentModel.DataAnnotations;

namespace HrDatabaseApp.ViewModels;

public class RegisterViewModel
{
    [Required(ErrorMessage = "請輸入姓名")]
    [Display(Name = "姓名")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "請輸入帳號")]
    [Display(Name = "帳號")]
    public string UserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "請輸入 Email")]
    [EmailAddress(ErrorMessage = "Email 格式不正確")]
    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "請輸入密碼")]
    [DataType(DataType.Password)]
    [MinLength(6, ErrorMessage = "密碼至少 6 碼")]
    [Display(Name = "密碼")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "請再次輸入密碼")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "兩次密碼不一致")]
    [Display(Name = "確認密碼")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
