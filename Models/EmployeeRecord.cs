using System.ComponentModel.DataAnnotations;

namespace HrDatabaseApp.Models;

public class EmployeeRecord
{
    public int Id { get; set; }

    [Required]
    [Display(Name = "員工編號")]
    [StringLength(20)]
    public string EmployeeNo { get; set; } = string.Empty;

    [Required]
    [Display(Name = "姓名")]
    [StringLength(80)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [Display(Name = "部門")]
    [StringLength(80)]
    public string Department { get; set; } = string.Empty;

    [Required]
    [Display(Name = "職稱")]
    [StringLength(80)]
    public string JobTitle { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [Display(Name = "Email")]
    [StringLength(120)]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "電話")]
    [StringLength(30)]
    public string Phone { get; set; } = string.Empty;

    [Display(Name = "到職日")]
    [DataType(DataType.Date)]
    public DateTime HireDate { get; set; }

    [Display(Name = "月薪")]
    [Range(0, 9999999)]
    public decimal Salary { get; set; }

    [Display(Name = "備註")]
    [StringLength(300)]
    public string Notes { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
