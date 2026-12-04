using System.ComponentModel.DataAnnotations;

namespace RisWebDemo.Models;

/// <summary>字段类型，决定设计器给出什么控件。</summary>
public enum ReportFieldType
{
    Text = 0,
    Number = 1,
    Date = 2,
    Bool = 3
}

/// <summary>
/// 可统计字段的元数据。
/// 实施工程师在设计器里看到的是这些中文标签，看不到也不关心底层表名与列名；
/// 新增一个可统计维度，研发只要在这里加一条记录，不用改任何页面代码。
/// </summary>
public class ReportField
{
    public int Id { get; set; }

    /// <summary>所属数据集，目前有 ExamReport（检查报告宽表）。</summary>
    [Required, StringLength(32)]
    public string DataSet { get; set; } = "ExamReport";

    /// <summary>字段唯一键，前端只传这个，服务端据此回表取 SQL 表达式。</summary>
    [Required, StringLength(48)]
    public string Key { get; set; } = string.Empty;

    /// <summary>SQL 表达式，只允许来自这张元数据表，前端传什么都必须匹配到已有记录。</summary>
    [Required, StringLength(120)]
    public string Column { get; set; } = string.Empty;

    /// <summary>中文名，直接作为报表的表头。</summary>
    [Required, StringLength(48)]
    public string Label { get; set; } = string.Empty;

    public ReportFieldType Type { get; set; }

    /// <summary>可用的聚合方式，逗号分隔（Count,Sum,Avg,Max,Min）；空表示不能做指标。</summary>
    [StringLength(40)]
    public string Aggregate { get; set; } = string.Empty;

    /// <summary>能否当分组维度。</summary>
    public bool CanGroup { get; set; }

    /// <summary>能否当筛选条件。</summary>
    public bool CanFilter { get; set; }

    public int SortOrder { get; set; }

    /// <summary>设计器里显示在指标后面的聚合说明。</summary>
    public string AggregateText() => (Aggregate ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
        .FirstOrDefault()?.Trim().ToLowerInvariant() switch
    {
        "count" => "计数",
        "sum" => "求和",
        "avg" => "平均",
        "max" => "最大",
        "min" => "最小",
        _ => ""
    };
}

/// <summary>报表定义方式。</summary>
public enum ReportMode
{
    /// <summary>勾选维度/指标，服务端拼 SQL。</summary>
    Structured = 0,

    /// <summary>实施直接写 SQL 文本。</summary>
    Sql = 1
}

/// <summary>SQL 模式下的一个查询参数。</summary>
public class ReportParam
{
    /// <summary>参数名，不带 @，例如 from。</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>页面上的中文标签。</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>date / text。</summary>
    public string Type { get; set; } = "text";

    /// <summary>默认值，日期支持 today、-30 这类相对写法。</summary>
    public string? Default { get; set; }
}

/// <summary>
/// 报表定义。结构化存储「维度 + 指标 + 筛选」，由服务端生成 SQL，
/// 实施不用写 SQL，也就不存在执行任意 SQL 的风险。
/// </summary>
public class ReportDefinition
{
    public int Id { get; set; }

    [Required, StringLength(48)]
    public string Code { get; set; } = string.Empty;

    [Required, StringLength(48)]
    public string Name { get; set; } = string.Empty;

    [StringLength(24)]
    public string Category { get; set; } = "综合";

    [StringLength(32)]
    public string DataSet { get; set; } = "ExamReport";

    /// <summary>定义方式：勾选式 或 SQL 手写。</summary>
    public ReportMode Mode { get; set; } = ReportMode.Structured;

    /// <summary>SQL 模式下实施写的 SQL，参数用 @name。</summary>
    public string SqlText { get; set; } = string.Empty;

    /// <summary>SQL 模式的参数定义（ReportParam 数组的 JSON）。</summary>
    public string ParamJson { get; set; } = string.Empty;

    /// <summary>维度/指标/筛选/排序的 JSON。</summary>
    public string DefinitionJson { get; set; } = string.Empty;

    [StringLength(200)]
    public string Description { get; set; } = string.Empty;

    /// <summary>未发布的报表不出现在医生端目录里。</summary>
    public bool IsPublished { get; set; }

    public int CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

/// <summary>一次查询的结构化描述。设计器与运行页共用。</summary>
public class ReportQuery
{
    public string DataSet { get; set; } = "ExamReport";

    /// <summary>分组维度（字段 Column）。</summary>
    public List<string> Dimensions { get; set; } = new();

    /// <summary>统计指标。</summary>
    public List<ReportMetric> Metrics { get; set; } = new();

    /// <summary>筛选条件。</summary>
    public List<ReportFilter> Filters { get; set; } = new();

    /// <summary>排序：指标 Label + 方向（asc/desc）。</summary>
    public string? OrderBy { get; set; }
}

/// <summary>指标：对某字段做聚合。</summary>
public class ReportMetric
{
    /// <summary>字段 Column；Count 类型的报告数用 "*"。</summary>
    public string Column { get; set; } = "*";

    /// <summary>Count / Sum / Avg / Max / Min。</summary>
    public string Agg { get; set; } = "Count";

    /// <summary>自定义表头，留空用「字段名+聚合」自动生成。</summary>
    public string? Label { get; set; }
}

/// <summary>筛选条件。值来自运行页表单，永远走参数绑定，不拼字符串。</summary>
public class ReportFilter
{
    public string Column { get; set; } = string.Empty;

    /// <summary>Between（日期区间）/ Equal / Like。</summary>
    public string Op { get; set; } = "Equal";

    /// <summary>参数名，例如 from、to、department。</summary>
    public string? Param { get; set; }
}

/// <summary>查询结果：动态列 + 行。</summary>
public class ReportResult
{
    public List<string> Columns { get; set; } = new();

    public List<object?[]> Rows { get; set; } = new();

    /// <summary>本次实际执行的 SQL，设计器里可展开看，便于排查口径。</summary>
    public string Sql { get; set; } = string.Empty;

    /// <summary>命中的参数值，运行页回填用。</summary>
    public Dictionary<string, string> Parameters { get; set; } = new();

    public bool Truncated { get; set; }
}
