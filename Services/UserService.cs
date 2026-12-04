using RisWebDemo.Data;
using RisWebDemo.Models;

namespace RisWebDemo.Services;

/// <summary>用户与角色管理，仅管理员可操作。</summary>
public class UserService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUser _current;
    private readonly AuditService _audit;

    public UserService(AppDbContext db, ICurrentUser current, AuditService audit)
    {
        _db = db;
        _current = current;
        _audit = audit;
    }

    public List<User> All() => _db.Users.OrderBy(u => u.Id).ToList();

    public User? Find(int id) => _db.Users.FirstOrDefault(u => u.Id == id);

    public User? Authenticate(string username, string password)
    {
        var user = _db.Users.FirstOrDefault(u => u.Username == username.Trim());
        if (user is null || !user.IsActive) return null;
        return PasswordHasher.Verify(password, user.PasswordHash) ? user : null;
    }

    public void Create(string username, string password, string displayName, UserRole role)
    {
        EnsureAdmin();

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            throw new BusinessException("用户名和密码不能为空。");

        if (password.Length < 6)
            throw new BusinessException("密码至少 6 位。");

        if (_db.Users.Any(u => u.Username == username.Trim()))
            throw new BusinessException($"用户名「{username}」已存在。");

        var user = new User
        {
            Username = username.Trim(),
            PasswordHash = PasswordHasher.Hash(password),
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? username.Trim() : displayName.Trim(),
            Role = role,
            IsActive = true,
            CreatedAt = DateTime.Now
        };

        _db.Users.Add(user);
        _db.SaveChanges();
        _audit.Log("新增用户", $"用户名 {user.Username}，角色 {role.RoleText()}");
    }

    public void ResetPassword(int userId, string newPassword)
    {
        EnsureAdmin();

        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
            throw new BusinessException("新密码至少 6 位。");

        var user = _db.Users.FirstOrDefault(u => u.Id == userId)
            ?? throw new BusinessException("用户不存在。");

        user.PasswordHash = PasswordHasher.Hash(newPassword);
        _db.SaveChanges();
        _audit.Log("重置密码", $"用户名 {user.Username}");
    }

    public void ToggleActive(int userId)
    {
        EnsureAdmin();

        var user = _db.Users.FirstOrDefault(u => u.Id == userId)
            ?? throw new BusinessException("用户不存在。");

        if (user.Id == _current.Id)
            throw new BusinessException("不能停用当前登录账号。");

        user.IsActive = !user.IsActive;
        _db.SaveChanges();
        _audit.Log("启用/停用用户", $"用户名 {user.Username} → {(user.IsActive ? "启用" : "停用")}");
    }

    private void EnsureAdmin()
    {
        if (!_current.IsInRole(UserRole.Admin))
            throw new BusinessException("该操作仅管理员可执行。");
    }
}
