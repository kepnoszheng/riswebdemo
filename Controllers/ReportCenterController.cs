using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RisWebDemo.Data;
using RisWebDemo.Models;
using RisWebDemo.Services;

namespace RisWebDemo.Controllers;

/// <summary>
/// 动态报表中心。
/// 目录与运行对所有登录用户开放（医生自助看数），
/// 设计器所有人可用来做临时查询，但保存/发布/删除只有管理员（实施工程师）能做。
/// </summary>
[Authorize]
public class ReportCenterController : BaseController
{
    private readonly ReportCenterService _svc;
    private readonly ICurrentUser _me;

    public ReportCenterController(ReportCenterService svc, ICurrentUser me)
    {
        _svc = svc;
        _me = me;
    }

    // ---------------- 报表目录 ----------------

    public IActionResult Index()
    {
        var list = User.IsInRole("Admin") ? _svc.ListAll() : _svc.ListPublished();
        return View(list);
    }

    // ---------------- 运行报表 ----------------

    [HttpGet]
    public IActionResult Run(string code)
    {
        var def = _svc.Get(code);
        if (def == null) return NotFound();
        if (!def.IsPublished && !User.IsInRole("Admin")) return Forbid();

        PrepareRunView(def, _svc.Parse(def.DefinitionJson), new Dictionary<string, string?>());
        return View();
    }

    [HttpPost]
    public IActionResult Run(string code, IFormCollection form)
    {
        var def = _svc.Get(code);
        if (def == null) return NotFound();
        if (!def.IsPublished && !User.IsInRole("Admin")) return Forbid();

        var query = _svc.Parse(def.DefinitionJson);
        var raw = form.Where(kv => !kv.Key.StartsWith("__"))
                      .ToDictionary(kv => kv.Key, kv => (string?)kv.Value);
        PrepareRunView(def, query, raw);
        return View();
    }

    /// <summary>导出 CSV，参数走查询串，便于把链接收藏成常用报表。</summary>
    [HttpGet]
    public IActionResult Export(string code)
    {
        var def = _svc.Get(code);
        if (def == null) return NotFound();
        if (!def.IsPublished && !User.IsInRole("Admin")) return Forbid();

        var query = _svc.Parse(def.DefinitionJson);
        var raw = Request.Query.Where(kv => !kv.Key.StartsWith("__"))
                               .ToDictionary(kv => kv.Key, kv => (string?)kv.Value);
        try
        {
            var result = _svc.Execute(query, raw);
            var bytes = Encoding.UTF8.GetPreamble()
                .Concat(Encoding.UTF8.GetBytes(_svc.ToCsv(result)))
                .ToArray();
            return File(bytes, "text/csv", $"{def.Name}_{DateTime.Now:yyyyMMddHHmm}.csv");
        }
        catch (BusinessException ex)
        {
            Fail(ex.Message);
            return RedirectToAction(nameof(Run), new { code });
        }
    }

    // ---------------- 设计器 ----------------

    /// <summary>构建器。id=0 为新建，也是医生自助查询的入口（不落库）。</summary>
    public IActionResult Build(int id = 0)
    {
        var def = id > 0 ? _svc.GetById(id) : null;

        ViewBag.CanSave = User.IsInRole("Admin");
        ViewBag.Definition = def;
        ViewBag.DataSet = "ExamReport";
        ViewBag.DataSetName = ReportFieldDefaults.DataSetNames["ExamReport"];

        ViewBag.GroupFields = _svc.GroupFields();
        ViewBag.MetricFields = _svc.MetricFields();
        ViewBag.FilterFields = _svc.FilterFields();
        ViewBag.QueryJson = def?.DefinitionJson
            ?? """{"dataSet":"ExamReport","dimensions":["d.author"],"metrics":[{"column":"m.count","agg":"Count","label":"报告数"}],"filters":[{"column":"d.day","op":"Between","param":"date"}],"orderBy":"m.count desc"}""";
        ViewBag.Name = def?.Name ?? "";
        ViewBag.Code = def?.Code ?? "";
        ViewBag.Category = def?.Category ?? "综合";
        ViewBag.Description = def?.Description ?? "";
        ViewBag.IsPublished = def?.IsPublished ?? false;
        return View();
    }

    /// <summary>试运行：点「预览」直接出表格，不落库。</summary>
    [HttpPost]
    public IActionResult Preview([FromBody] PreviewRequest req)
    {
        if (req?.Query == null) return Json(new { ok = false, error = "缺少查询定义" });
        try
        {
            var result = _svc.Execute(req.Query, req.Params ?? new());
            return Json(new
            {
                ok = true,
                columns = result.Columns,
                rows = result.Rows,
                sql = result.Sql,
                truncated = result.Truncated
            });
        }
        catch (BusinessException ex)
        {
            return Json(new { ok = false, error = ex.Message });
        }
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public IActionResult Save(int id, string code, string name, string category, string description,
        string definitionJson, bool isPublished)
    {
        var def = new ReportDefinition
        {
            Id = id,
            Code = (code ?? "").Trim(),
            Name = (name ?? "").Trim(),
            Category = string.IsNullOrWhiteSpace(category) ? "综合" : category.Trim(),
            DataSet = "ExamReport",
            Description = description ?? "",
            DefinitionJson = definitionJson ?? "",
            IsPublished = isPublished
        };

        if (string.IsNullOrWhiteSpace(def.Code) || string.IsNullOrWhiteSpace(def.Name))
        {
            Fail("报表编码与名称不能为空");
            return RedirectToAction(nameof(Build), new { id });
        }

        Try(() => _svc.Save(def, _me.Id ?? 0), $"报表「{def.Name}」已保存");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public IActionResult Delete(int id)
    {
        Try(() => _svc.Delete(id), "报表已删除");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public IActionResult Publish(int id, bool published)
    {
        Try(() => _svc.SetPublished(id, published), published ? "已发布到医生端" : "已下架");
        return RedirectToAction(nameof(Index));
    }

    // ---------------- 私有 ----------------

    private void PrepareRunView(ReportDefinition def, ReportQuery query, Dictionary<string, string?> raw)
    {
        var all = _svc.FilterFields();
        var keys = query.Filters.Select(f => f.Column).ToHashSet();
        var filterFields = all.Where(f => keys.Contains(f.Key)).ToList();

        var from = DateTime.Today.AddDays(-30);
        var to = DateTime.Today;

        // 首次进入（没带任何参数）：给日期类筛选填默认近 30 天，打开就有数据
        if (raw.Count == 0)
        {
            foreach (var f in filterFields.Where(f => f.Type == ReportFieldType.Date))
            {
                var flt = query.Filters.FirstOrDefault(x => x.Column == f.Key);
                var p = string.IsNullOrWhiteSpace(flt?.Param) ? f.Key.Split('.').Last() : flt!.Param!;
                raw[p + "_from"] = from.ToString("yyyy-MM-dd");
                raw[p + "_to"] = to.ToString("yyyy-MM-dd");
            }
        }

        ViewBag.Definition = def;
        ViewBag.Query = query;
        ViewBag.FilterFields = filterFields;
        ViewBag.Raw = raw;
        ViewBag.From = from.ToString("yyyy-MM-dd");
        ViewBag.To = to.ToString("yyyy-MM-dd");

        try { ViewBag.Result = _svc.Execute(query, raw); }
        catch (BusinessException ex) { ViewBag.Error = ex.Message; }
    }
}

/// <summary>预览请求：查询定义 + 参数值。</summary>
public class PreviewRequest
{
    public ReportQuery? Query { get; set; }
    public Dictionary<string, string?>? Params { get; set; }
}

