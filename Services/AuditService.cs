using RisWebDemo.Data;
using RisWebDemo.Models;

namespace RisWebDemo.Services;

/// <summary>关键操作审计。日志本身失败不应影响主流程，因此内部吞掉数据库异常。</summary>
public class AuditService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUser _current;
    private readonly ILogger<AuditService> _logger;

    public AuditService(AppDbContext db, ICurrentUser current, ILogger<AuditService> logger)
    {
        _db = db;
        _current = current;
        _logger = logger;
    }

    public void Log(string action, string detail) => Log(_current.Username, action, detail);

    /// <summary>指定操作人写入。登录动作发生在 Claims 写入之前，需要显式传用户名。</summary>
    public void Log(string userName, string action, string detail)
    {
        try
        {
            _db.AuditLogs.Add(new AuditLog
            {
                UserName = string.IsNullOrWhiteSpace(userName) ? "system" : userName,
                Action = action,
                Detail = detail,
                CreatedAt = DateTime.Now
            });
            _db.SaveChanges();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "写入审计日志失败: {Action}", action);
        }
    }

    public List<AuditLog> Recent(int take = 200) =>
        _db.AuditLogs.OrderByDescending(a => a.Id).Take(take).ToList();
}
