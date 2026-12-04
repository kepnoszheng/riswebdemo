using System.Security.Claims;
using RisWebDemo.Models;

namespace RisWebDemo.Services;

/// <summary>当前登录用户信息，从 Cookie 里的 Claims 解析，供服务层做权限守卫。</summary>
public interface ICurrentUser
{
    int? Id { get; }
    string Username { get; }
    string DisplayName { get; }
    string Initial { get; }
    UserRole? Role { get; }
    bool IsAuthenticated { get; }
    bool IsInRole(params UserRole[] roles);
}

public class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _accessor;

    public CurrentUser(IHttpContextAccessor accessor) => _accessor = accessor;

    private ClaimsPrincipal? Principal => _accessor.HttpContext?.User;

    public int? Id
    {
        get
        {
            var raw = Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(raw, out var id) ? id : null;
        }
    }

    public string Username => Principal?.FindFirst(ClaimTypes.Name)?.Value ?? "anonymous";

    public string DisplayName => Principal?.FindFirst("DisplayName")?.Value ?? "未登录";

    public string Initial => string.IsNullOrEmpty(DisplayName) ? "?" : DisplayName[..1];

    public UserRole? Role
    {
        get
        {
            var raw = Principal?.FindFirst(ClaimTypes.Role)?.Value;
            return Enum.TryParse<UserRole>(raw, out var role) ? role : null;
        }
    }

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public bool IsInRole(params UserRole[] roles) => Role is { } role && roles.Contains(role);
}

/// <summary>业务规则冲突时抛出，由全局过滤器转成页面提示，不向用户暴露异常堆栈。</summary>
public class BusinessException : Exception
{
    public BusinessException(string message) : base(message) { }
}
