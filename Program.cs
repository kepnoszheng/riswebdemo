using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using RisWebDemo.Data;
using RisWebDemo.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

// 数据访问：默认 SQLite，切换 Oracle 只需换 Provider 与连接串
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default")
                      ?? "Data Source=ris.db"));

builder.Services.AddHttpContextAccessor();

// 业务服务
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<AuditService>();

// PACS 对接参数：调阅模式、阅片器地址模板、AE Title 都在 appsettings.json 里换
builder.Services.Configure<PacsOptions>(builder.Configuration.GetSection(PacsOptions.Section));
builder.Services.AddScoped<PacsService>();
builder.Services.AddScoped<ExamService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<PatientService>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<DashboardService>();
builder.Services.AddScoped<WorkloadService>();
builder.Services.AddScoped<ReportCenterService>();

// Cookie 认证：登录态放在加密 Cookie 中，服务端不保存会话
builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/Denied";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Cookie.Name = "ris.auth";
        options.Cookie.HttpOnly = true;
    });

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// 首次启动建库并写入种子数据
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    DbSeeder.Initialize(db);
}

app.Run();
