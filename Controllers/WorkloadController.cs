using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RisWebDemo.Models;
using RisWebDemo.Services;

namespace RisWebDemo.Controllers;

/// <summary>
/// 工作量报表。报表查看放开给管理员与审核医生（科主任视角），
/// 口径配置与模板维护只给管理员／实施工程师。
/// </summary>
[Authorize(Roles = "Admin,Auditor")]
public class WorkloadController : BaseController
{
    private readonly WorkloadService _workload;

    public WorkloadController(WorkloadService workload) => _workload = workload;

    public IActionResult Index(DateTime? from, DateTime? to)
    {
        var (f, t) = Normalize(from, to);
        ViewData["From"] = f.ToString("yyyy-MM-dd");
        ViewData["To"] = t.ToString("yyyy-MM-dd");
        return View(_workload.Build(f, t));
    }

    /// <summary>导出 CSV。Excel 中文需带 BOM，否则乱码。</summary>
    public IActionResult Export(DateTime? from, DateTime? to)
    {
        var (f, t) = Normalize(from, to);
        var report = _workload.Build(f, t);
        var csv = _workload.ToCsv(report);

        var bytes = Encoding.UTF8.GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(csv))
            .ToArray();

        var fileName = $"工作量报表_{f:yyyyMMdd}-{t:yyyyMMdd}.csv";
        return File(bytes, "text/csv", fileName);
    }

    [Authorize(Roles = "Admin")]
    public IActionResult Config()
    {
        ViewBag.Templates = _workload.Templates();
        return View(_workload.ConfigItems());
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public IActionResult SaveConfig()
    {
        var items = _workload.ConfigItems();
        var values = new Dictionary<string, decimal>();
        var enabled = new HashSet<string>();

        foreach (var item in items)
        {
            var raw = Request.Form["v_" + item.Code].ToString();
            if (decimal.TryParse(raw, out var v)) values[item.Code] = v;

            if (Request.Form["e_" + item.Code].Count > 0) enabled.Add(item.Code);
        }

        Try(() => _workload.SaveValues(values, enabled), "工作量口径已保存。");
        return RedirectToAction(nameof(Config));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public IActionResult ResetDefaults()
    {
        Try(_workload.ResetDefaults, "已恢复默认口径。");
        return RedirectToAction(nameof(Config));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public IActionResult SaveTemplate(string? name, string? description)
    {
        Try(() => _workload.SaveTemplate(name ?? string.Empty, description), "模板已保存。");
        return RedirectToAction(nameof(Config));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public IActionResult ApplyTemplate(int id)
    {
        Try(() => _workload.ApplyTemplate(id), "模板已套用。");
        return RedirectToAction(nameof(Config));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    [ValidateAntiForgeryToken]
    public IActionResult DeleteTemplate(int id)
    {
        Try(() => _workload.DeleteTemplate(id), "模板已删除。");
        return RedirectToAction(nameof(Config));
    }

    /// <summary>默认统计近 30 天，样本足够看出分布。</summary>
    private static (DateTime From, DateTime To) Normalize(DateTime? from, DateTime? to)
    {
        var today = DateTime.Today;
        var f = from?.Date ?? today.AddDays(-29);
        var t = to?.Date ?? today;
        if (t < f) (f, t) = (t, f);
        return (f, t);
    }
}
