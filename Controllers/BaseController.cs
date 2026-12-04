using Microsoft.AspNetCore.Mvc;
using RisWebDemo.Services;

namespace RisWebDemo.Controllers;

/// <summary>
/// Controller 基类：统一把业务异常转成页面提示（TempData），避免每个 Action 重复 try/catch。
/// 业务规则本身不在这里判断，仍在 Service 层。
/// </summary>
public abstract class BaseController : Controller
{
    protected void Try(Action action, string successMessage)
    {
        try
        {
            action();
            TempData["Success"] = successMessage;
        }
        catch (BusinessException ex)
        {
            TempData["Error"] = ex.Message;
        }
    }

    protected void Fail(string message) => TempData["Error"] = message;
    protected void Ok(string message) => TempData["Success"] = message;
}
