using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;

namespace HrDatabaseApp.ViewModels;

public class ImportEmployeesViewModel
{
    [Required(ErrorMessage = "請選擇匯入檔案")]
    [Display(Name = "Excel 檔案")]
    public IFormFile? UploadFile { get; set; }
}
