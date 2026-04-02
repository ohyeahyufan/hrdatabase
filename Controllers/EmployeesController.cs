using HrDatabaseApp.Data;
using HrDatabaseApp.Models;
using HrDatabaseApp.Services;
using HrDatabaseApp.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HrDatabaseApp.Controllers;

[Authorize]
public class EmployeesController(AppDbContext db, SpreadsheetService spreadsheetService) : Controller
{
    public async Task<IActionResult> Index(string? keyword)
    {
        var query = db.EmployeeRecords.AsQueryable();

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            query = query.Where(item =>
                item.EmployeeNo.Contains(keyword) ||
                item.FullName.Contains(keyword) ||
                item.Department.Contains(keyword) ||
                item.JobTitle.Contains(keyword));
        }

        var employees = await query
            .OrderBy(item => item.EmployeeNo)
            .ToListAsync();

        ViewBag.Keyword = keyword;
        return View(employees);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new EmployeeRecord { HireDate = DateTime.Today });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(EmployeeRecord model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (await db.EmployeeRecords.AnyAsync(item => item.EmployeeNo == model.EmployeeNo))
        {
            ModelState.AddModelError(nameof(model.EmployeeNo), "此員工編號已存在");
            return View(model);
        }

        model.EmployeeNo = model.EmployeeNo.Trim();
        model.FullName = model.FullName.Trim();
        model.Department = model.Department.Trim();
        model.JobTitle = model.JobTitle.Trim();
        model.Email = model.Email.Trim();
        model.Phone = model.Phone.Trim();
        model.Notes = model.Notes?.Trim() ?? string.Empty;
        model.CreatedAt = DateTime.UtcNow;
        model.UpdatedAt = DateTime.UtcNow;
        db.EmployeeRecords.Add(model);
        await db.SaveChangesAsync();

        TempData["SuccessMessage"] = "已新增人員資料";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var employee = await db.EmployeeRecords.FindAsync(id);
        if (employee is null)
        {
            return NotFound();
        }

        return View(employee);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(EmployeeRecord model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var employee = await db.EmployeeRecords.FindAsync(model.Id);
        if (employee is null)
        {
            return NotFound();
        }

        if (await db.EmployeeRecords.AnyAsync(item => item.EmployeeNo == model.EmployeeNo && item.Id != model.Id))
        {
            ModelState.AddModelError(nameof(model.EmployeeNo), "此員工編號已存在");
            return View(model);
        }

        employee.EmployeeNo = model.EmployeeNo.Trim();
        employee.FullName = model.FullName.Trim();
        employee.Department = model.Department.Trim();
        employee.JobTitle = model.JobTitle.Trim();
        employee.Email = model.Email.Trim();
        employee.Phone = model.Phone.Trim();
        employee.HireDate = model.HireDate;
        employee.Salary = model.Salary;
        employee.Notes = model.Notes?.Trim() ?? string.Empty;
        employee.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync();
        TempData["SuccessMessage"] = "已更新人員資料";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var employee = await db.EmployeeRecords.FindAsync(id);
        if (employee is null)
        {
            return NotFound();
        }

        db.EmployeeRecords.Remove(employee);
        await db.SaveChangesAsync();
        TempData["SuccessMessage"] = "已刪除人員資料";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult Import()
    {
        return View(new ImportEmployeesViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Import(ImportEmployeesViewModel model)
    {
        if (!ModelState.IsValid || model.UploadFile is null)
        {
            return View(model);
        }

        var extension = Path.GetExtension(model.UploadFile.FileName).ToLowerInvariant();
        if (extension is not ".xls" and not ".xlsx")
        {
            ModelState.AddModelError(nameof(model.UploadFile), "請上傳 xls 或 xlsx 檔案");
            return View(model);
        }

        using var stream = model.UploadFile.OpenReadStream();
        List<EmployeeRecord> rows;
        try
        {
            rows = spreadsheetService.ParseFile(stream, model.UploadFile.FileName);
        }
        catch (Exception ex)
        {
            ModelState.AddModelError(nameof(model.UploadFile), $"匯入失敗：{ex.Message}");
            return View(model);
        }

        var importedCount = 0;
        foreach (var row in rows)
        {
            var employeeNo = row.EmployeeNo.Trim();
            var existing = await db.EmployeeRecords.FirstOrDefaultAsync(item => item.EmployeeNo == employeeNo);
            if (existing is null)
            {
                row.EmployeeNo = employeeNo;
                row.FullName = row.FullName.Trim();
                row.Department = row.Department.Trim();
                row.JobTitle = row.JobTitle.Trim();
                row.Email = row.Email.Trim();
                row.Phone = row.Phone.Trim();
                row.Notes = row.Notes.Trim();
                row.CreatedAt = DateTime.UtcNow;
                row.UpdatedAt = DateTime.UtcNow;
                db.EmployeeRecords.Add(row);
            }
            else
            {
                existing.FullName = row.FullName.Trim();
                existing.Department = row.Department.Trim();
                existing.JobTitle = row.JobTitle.Trim();
                existing.Email = row.Email.Trim();
                existing.Phone = row.Phone.Trim();
                existing.HireDate = row.HireDate;
                existing.Salary = row.Salary;
                existing.Notes = row.Notes.Trim();
                existing.UpdatedAt = DateTime.UtcNow;
            }

            importedCount++;
        }

        await db.SaveChangesAsync();
        TempData["SuccessMessage"] = $"成功匯入 {importedCount} 筆資料";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> ExportXlsx()
    {
        var employees = await db.EmployeeRecords.OrderBy(item => item.EmployeeNo).ToListAsync();
        var file = spreadsheetService.BuildXlsx(employees);
        return File(
            file,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"employees-{DateTime.Now:yyyyMMddHHmmss}.xlsx");
    }

    [HttpGet]
    public async Task<IActionResult> ExportXls()
    {
        var employees = await db.EmployeeRecords.OrderBy(item => item.EmployeeNo).ToListAsync();
        var file = spreadsheetService.BuildLegacyXls(employees);
        return File(
            file,
            "application/vnd.ms-excel",
            $"employees-{DateTime.Now:yyyyMMddHHmmss}.xls");
    }

    [HttpGet]
    public async Task<IActionResult> ExportWord()
    {
        var employees = await db.EmployeeRecords.OrderBy(item => item.EmployeeNo).ToListAsync();
        var file = spreadsheetService.BuildWordDocument(employees);
        return File(
            file,
            "application/msword",
            $"employees-{DateTime.Now:yyyyMMddHHmmss}.doc");
    }

    [HttpGet]
    public IActionResult DownloadTemplate()
    {
        var samples = new List<EmployeeRecord>
        {
            new()
            {
                EmployeeNo = "EMP001",
                FullName = "王小明",
                Department = "人資部",
                JobTitle = "專員",
                Email = "ming@example.com",
                Phone = "0912-345-678",
                HireDate = new DateTime(2024, 1, 15),
                Salary = 42000,
                Notes = "範例資料"
            }
        };

        var file = spreadsheetService.BuildXlsx(samples);
        return File(
            file,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "employee-template.xlsx");
    }
}
