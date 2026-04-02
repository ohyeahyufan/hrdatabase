using HrDatabaseApp.Data;
using HrDatabaseApp.Models;
using HrDatabaseApp.Services;
using HrDatabaseApp.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace HrDatabaseApp.Controllers;

public class AccountController(AppDbContext db, PasswordService passwordService) : Controller
{
    [HttpGet]
    public IActionResult Login()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Employees");
        }

        return View(new LoginViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await db.AppUsers.FirstOrDefaultAsync(item => item.UserName == model.UserName.Trim());
        if (user is null || !passwordService.VerifyPassword(model.Password, user.PasswordHash))
        {
            ModelState.AddModelError(string.Empty, "帳號或密碼錯誤");
            return View(model);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.UserName),
            new(ClaimTypes.Email, user.Email),
            new("FullName", user.FullName),
            new(ClaimTypes.Role, user.Role)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity));

        TempData["SuccessMessage"] = $"歡迎回來，{user.FullName}";
        return RedirectToAction("Index", "Employees");
    }

    [HttpGet]
    public IActionResult Register()
    {
        return View(new RegisterViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var userName = model.UserName.Trim();
        var email = model.Email.Trim();

        if (await db.AppUsers.AnyAsync(item => item.UserName == userName))
        {
            ModelState.AddModelError(nameof(model.UserName), "此帳號已被使用");
            return View(model);
        }

        if (await db.AppUsers.AnyAsync(item => item.Email == email))
        {
            ModelState.AddModelError(nameof(model.Email), "此 Email 已被使用");
            return View(model);
        }

        var user = new AppUser
        {
            FullName = model.FullName.Trim(),
            UserName = userName,
            Email = email,
            PasswordHash = passwordService.HashPassword(model.Password)
        };

        db.AppUsers.Add(user);
        await db.SaveChangesAsync();

        TempData["SuccessMessage"] = "註冊完成，請登入系統";
        return RedirectToAction(nameof(Login));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }
}
