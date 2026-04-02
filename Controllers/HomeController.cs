using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrDatabaseApp.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Employees");
        }

        return View();
    }

    [Authorize]
    public IActionResult Privacy()
    {
        return View();
    }
}
