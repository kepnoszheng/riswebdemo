using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RisWebDemo.Models;
using RisWebDemo.Services;

namespace RisWebDemo.Controllers;

[Authorize(Roles = "Admin")]
public class UserController : BaseController
{
    private readonly UserService _users;

    public UserController(UserService users) => _users = users;

    public IActionResult Index(int? userId)
    {
        ViewData["UserId"] = userId;
        ViewData["Selected"] = userId is { } id ? _users.Find(id) : null;
        return View(_users.All());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Create(string username, string password, string displayName, UserRole role)
    {
        Try(() => _users.Create(username, password, displayName, role), $"用户「{username}」创建成功。");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult ResetPassword(int userId, string newPassword)
    {
        Try(() => _users.ResetPassword(userId, newPassword), "密码已重置。");
        return RedirectToAction(nameof(Index), new { userId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult ToggleActive(int userId)
    {
        Try(() => _users.ToggleActive(userId), "账号状态已变更。");
        return RedirectToAction(nameof(Index), new { userId });
    }
}
