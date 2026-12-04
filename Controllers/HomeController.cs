using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RisWebDemo.Services;

namespace RisWebDemo.Controllers;

[Authorize]
public class HomeController : Controller
{
    private readonly DashboardService _dashboard;

    public HomeController(DashboardService dashboard) => _dashboard = dashboard;

    public IActionResult Index() => View(_dashboard.Load());

    [AllowAnonymous]
    public IActionResult Error()
    {
        Response.StatusCode = 500;
        return View();
    }
}
