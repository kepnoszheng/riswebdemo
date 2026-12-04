using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RisWebDemo.Data;
using RisWebDemo.Models;
using RisWebDemo.Services;

namespace RisWebDemo.Controllers;

/// <summary>
/// 动态报表中心。
/// 两条路：勾选式（Structured，服务端拼 SQL）与 SQL 模式（实施自己写 SQL）。
/// 目录与运行对所有登录用户开放；新建/保存/发布/删除仅管理员（实施工程师）。
/// </summary>
[Authorize]
public class ReportCenterController : BaseController
{
    private readonly ReportCenterService _svc;
    private readonly ICurrentUser _me;

    /// <summary>新建 SQL 报表时给一段能直接跑的示例，避免面对空白编辑器。</summary>
    private const string SampleSql = """
        -- 医生工作量：报告数 / 阳性数，按报告医生汇总
        -- 参数用 @名字，页面会自动识别并生成输入框
        SELECT ua.DisplayName      AS 报告医生,
               COUNT(*)            AS 报告数,
               SUM(r.IsPositive)   AS 阳性数
        FROM Reports r
        JOIN Exams e       ON e.Id  = r.ExamId
        LEFT JOIN Users ua ON ua.Id = r.AuthorId
        WHERE r.Status = 2
          AND date(r.AuditedAt) BETWEEN @from AND @to
        GROUP BY ua.DisplayName
        ORDER BY 报告数 DESC
        """;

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

        PrepareRunView(def, new Dictionary<string, string?>());
        return View();
    }

    [HttpPost]
    public IActionResult Run(string code, IFormCollection form)
    {
        var def = _svc.Get(code);
        if (def == null) return NotFound();
        if (!def.IsPublished && !User.IsInRole("Admin")) return Forbid();

        var raw = form.Where(kv => !kv.Key.StartsWith("__"))
                      .ToDictionary(kv => kv.Key, kv => (string?)kv.Value);
        PrepareRunView(def, raw);
        return View();
    }

    /// <summary>导出 CSV，参数走查询串，便于把链接收藏成常用报表。</summary>
    [HttpGet]
    public IActionResult Export(string code)
    {
        var def = _svc.Get(code);
        if (def == null) return NotFound();
        if (!def.IsPublished && !User.IsInRole("Admin")) return Forbid();

        var raw = Request.Query.Where(kv => !kv.Key.StartsWith("__"))
                               .ToDictionary(kv => kv.Key, kv => (string?)kv.Value);
        try
        {
            var result = _svc.ExecuteDefinition(def, raw);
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

    // ---------------- 勾选式设计器 ----------------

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
            Mode = ReportMode.Structured,
            DefinitionJson = definitionJson ?? "",
            Description = description ?? "",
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

    // ---------------- SQL 设计器 ----------------

    /// <summary>SQL 编辑器：写 SQL、自动识别参数、试运行、保存。</summary>
    public IActionResult Sql(int id = 0)
    {
        var def = id > 0 ? _svc.GetById(id) : null;

        ViewBag.CanSave = User.IsInRole("Admin");
        ViewBag.Definition = def;
        ViewBag.Name = def?.Name ?? "";
        ViewBag.Code = def?.Code ?? "";
        ViewBag.Category = def?.Category ?? "综合";
        ViewBag.Description = def?.Description ?? "";
        ViewBag.IsPublished = def?.IsPublished ?? false;
        ViewBag.SqlText = def != null && !string.IsNullOrWhiteSpace(def.SqlText) ? def.SqlText : SampleSql;
        ViewBag.ParamJson = def?.ParamJson ?? "";
        return View();
    }

    /// <summary>SQL 试运行。</summary>
    [HttpPost]
    public IActionResult SqlPreview([FromBody] SqlPreviewRequest req)
    {
        if (string.IsNullOrWhiteSpace(req?.Sql))
            return Json(new { ok = false, error = "SQL 不能为空" });
        try
        {
            var result = _svc.ExecuteSql(req.Sql, req.Params ?? new(), _svc.ParseParams(req.ParamJson));
            return Json(new
            {
                ok = true,
                columns = result.Columns,
                rows = result.Rows,
                sql = result.Sql,
                truncated = result.Truncated,
                paramsUsed = result.Parameters
            });
        }
        catch (BusinessException ex)
        {
            return Json(new { ok = false, error = ex.Message });
        }
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public IActionResult SaveSql(int id, string code, string name, string category, string description,
        string sqlText, string paramJson, bool isPublished)
    {
        var def = new ReportDefinition
        {
            Id = id,
            Code = (code ?? "").Trim(),
            Name = (name ?? "").Trim(),
            Category = string.IsNullOrWhiteSpace(category) ? "综合" : category.Trim(),
            DataSet = "ExamReport",
            Mode = ReportMode.Sql,
            SqlText = sqlText ?? "",
            ParamJson = paramJson ?? "",
            DefinitionJson = "",
            Description = description ?? "",
            IsPublished = isPublished
        };

        if (string.IsNullOrWhiteSpace(def.Code) || string.IsNullOrWhiteSpace(def.Name))
        {
            Fail("报表编码与名称不能为空");
            return RedirectToAction(nameof(Sql), new { id });
        }

        try
        {
            _svc.ValidateSql(def.SqlText);
        }
        catch (BusinessException ex)
        {
            Fail($"保存失败：{ex.Message}");
            return RedirectToAction(nameof(Sql), new { id });
        }

        Try(() => _svc.Save(def, _me.Id ?? 0), $"报表「{def.Name}」已保存");
        return RedirectToAction(nameof(Index));
    }

    // ---------------- 通用维护 ----------------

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

    private void PrepareRunView(ReportDefinition def, Dictionary<string, string?> raw)
    {
        var isSql = def.Mode == ReportMode.Sql;
        var paramDefs = isSql ? _svc.ParseParams(def.ParamJson) : new List<ReportParam>();
        var query = isSql ? new ReportQuery() : _svc.Parse(def.DefinitionJson);

        var from = DateTime.Today.AddDays(-30);
        var to = DateTime.Today;

        // 首次进入（没带参数）按定义里的默认值回填
        if (raw.Count == 0)
        {
            if (isSql)
            {
                foreach (var p in paramDefs)
                {
                    var dv = ReportCenterService.ResolveDefault(p.Default);
                    if (!string.IsNullOrWhiteSpace(dv)) raw[p.Name] = dv;
                }
            }
            else
            {
                foreach (var f in _svc.FilterFields().Where(f => f.Type == ReportFieldType.Date))
                {
                    var flt = query.Filters.FirstOrDefault(x => x.Column == f.Key);
                    if (flt == null) continue;
                    var p = string.IsNullOrWhiteSpace(flt.Param) ? f.Key.Split('.').Last() : flt.Param!;
                    raw[p + "_from"] = from.ToString("yyyy-MM-dd");
                    raw[p + "_to"] = to.ToString("yyyy-MM-dd");
                }
            }
        }

        ViewBag.Definition = def;
        ViewBag.IsSqlMode = isSql;
        ViewBag.Query = query;
        ViewBag.ParamDefs = paramDefs;
        ViewBag.FilterFields = isSql
            ? new List<ReportField>()
            : _svc.FilterFields().Where(f => query.Filters.Any(x => x.Column == f.Key)).ToList();
        ViewBag.Raw = raw;
        ViewBag.From = from.ToString("yyyy-MM-dd");
        ViewBag.To = to.ToString("yyyy-MM-dd");

        try { ViewBag.Result = _svc.ExecuteDefinition(def, raw); }
        catch (BusinessException ex) { ViewBag.Error = ex.Message; }
    }
}

/// <summary>预览请求：查询定义 + 参数值。</summary>
public class PreviewRequest
{
    public ReportQuery? Query { get; set; }
    public Dictionary<string, string?>? Params { get; set; }
}

/// <summary>SQL 试运行请求。</summary>
public class SqlPreviewRequest
{
    public string? Sql { get; set; }
    public string? ParamJson { get; set; }
    public Dictionary<string, string?>? Params { get; set; }
}
