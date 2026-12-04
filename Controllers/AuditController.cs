using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RisWebDemo.Services;

namespace RisWebDemo.Controllers;

[Authorize(Roles = "Admin")]
public class AuditController : Controller
{
    private readonly AuditService _audit;

    public AuditController(AuditService audit) => _audit = audit;

    public IActionResult Index() => View(_audit.Recent());
}
