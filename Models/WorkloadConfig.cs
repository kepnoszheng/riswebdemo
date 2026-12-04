using System.ComponentModel.DataAnnotations;

namespace RisWebDemo.Models;

/// <summary>工作量指标的配置分组。</summary>
public enum WorkloadGroup
{
    /// <summary>分类权重：不同检查类别的报告折算多少标准工作量。</summary>
    ModalityWeight = 0,

    /// <summary>折算系数：急诊等特殊报告的倍数。</summary>
    Factor = 1,

    /// <summary>加项：会诊、双签等正向加分。</summary>
    Bonus = 2,

    /// <summary>扣项：报告修改、撤回重发等负向扣分。</summary>
    Penalty = 3,

    /// <summary>时效阈值：超时判定标准。</summary>
    Threshold = 4,

    /// <summary>显示开关：报表各区块是否展示。</summary>
    Display = 5
}

/// <summary>
/// 工作量报表的可配置项。由实施工程师在网页上维护，不写死在代码里，
/// 不同医院、不同科室的报告权重与时限口径差异很大。
/// </summary>
public class WorkloadConfigItem
{
    public int Id { get; set; }

    /// <summary>配置键，唯一，代码按此键取值。</summary>
    [Required, StringLength(48)]
    public string Code { get; set; } = string.Empty;

    [Required, StringLength(48)]
    public string Name { get; set; } = string.Empty;

    public WorkloadGroup Group { get; set; }

    /// <summary>配置值。权重/系数/加分/扣分为小数，阈值为分钟数，开关用 1/0。</summary>
    public decimal Value { get; set; }

    /// <summary>单位说明，仅用于界面展示。</summary>
    [StringLength(8)]
    public string Unit { get; set; } = string.Empty;

    public bool Enabled { get; set; } = true;

    public int SortOrder { get; set; }

    [StringLength(200)]
    public string Description { get; set; } = string.Empty;
}

/// <summary>
/// 报表模板：保存某一时刻的整份配置快照。
/// 实施工程师调好一套口径后可存为模板，换院区或换季度时直接套用。
/// </summary>
public class WorkloadTemplate
{
    public int Id { get; set; }

    [Required, StringLength(48)]
    public string Name { get; set; } = string.Empty;

    [StringLength(200)]
    public string Description { get; set; } = string.Empty;

    /// <summary>配置快照（Code → Value/Enabled 的 JSON）。</summary>
    public string ConfigJson { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>默认配置口径。首次建库写入，也可一键恢复。</summary>
public static class WorkloadDefaults
{
    public static List<WorkloadConfigItem> Items() => new()
    {
        // 分类权重：决定一份该类报告折算多少标准工作量
        new() { Code = "Weight.DR", Name = "DR 权重", Group = WorkloadGroup.ModalityWeight, Value = 1.0m, Unit = "分", SortOrder = 10, Description = "摄影类检查，工作量基准" },
        new() { Code = "Weight.CT", Name = "CT 权重", Group = WorkloadGroup.ModalityWeight, Value = 1.2m, Unit = "分", SortOrder = 11, Description = "断层扫描，阅片量高于 DR" },
        new() { Code = "Weight.MR", Name = "MR 权重", Group = WorkloadGroup.ModalityWeight, Value = 1.5m, Unit = "分", SortOrder = 12, Description = "序列多、阅片耗时最长" },
        new() { Code = "Weight.US", Name = "超声权重", Group = WorkloadGroup.ModalityWeight, Value = 0.8m, Unit = "分", SortOrder = 13, Description = "即时出报告，单份耗时较短" },
        new() { Code = "Weight.RF", Name = "胃肠权重", Group = WorkloadGroup.ModalityWeight, Value = 1.1m, Unit = "分", SortOrder = 14, Description = "透视+摄片，需动态观察" },
        new() { Code = "Weight.NM", Name = "核医学权重", Group = WorkloadGroup.ModalityWeight, Value = 1.3m, Unit = "分", SortOrder = 15, Description = "功能显像，图像判读复杂" },

        // 折算系数
        new() { Code = "Factor.Emergency", Name = "急诊报告系数", Group = WorkloadGroup.Factor, Value = 1.5m, Unit = "倍", SortOrder = 20, Description = "急诊报告在分类权重基础上再乘此系数，常用 1.5～2.0" },
        new() { Code = "Weight.Review", Name = "审核基准权重", Group = WorkloadGroup.Factor, Value = 1.0m, Unit = "分", SortOrder = 21, Description = "每份审核报告的基础分，急诊审核同样乘急诊系数" },

        // 加项
        new() { Code = "Bonus.Consultation", Name = "会诊加分", Group = WorkloadGroup.Bonus, Value = 0.5m, Unit = "分", SortOrder = 30, Description = "每参与一例会诊追加的分值" },
        new() { Code = "Bonus.DoubleSign", Name = "双签加分", Group = WorkloadGroup.Bonus, Value = 0.3m, Unit = "分", SortOrder = 31, Description = "双签报告每例追加的分值" },

        // 扣项
        new() { Code = "Penalty.Modify", Name = "报告修改扣分", Group = WorkloadGroup.Penalty, Value = 0.2m, Unit = "分", SortOrder = 40, Description = "每修改一次扣减，属质控负向项" },
        new() { Code = "Penalty.Withdraw", Name = "撤回重发扣分", Group = WorkloadGroup.Penalty, Value = 0.5m, Unit = "分", SortOrder = 41, Description = "每撤回重发一次扣减，属质控负向项" },
        new() { Code = "Penalty.Overtime", Name = "超时报告扣分", Group = WorkloadGroup.Penalty, Value = 0.1m, Unit = "分", SortOrder = 42, Description = "每份超时报告扣减" },

        // 时效阈值
        new() { Code = "Threshold.NormalMinutes", Name = "普通报告时限", Group = WorkloadGroup.Threshold, Value = 240m, Unit = "分钟", SortOrder = 50, Description = "检查完成到报告发布的时限，超出记为超时" },
        new() { Code = "Threshold.EmergencyMinutes", Name = "急诊报告时限", Group = WorkloadGroup.Threshold, Value = 60m, Unit = "分钟", SortOrder = 51, Description = "急诊报告时限，常见 30 或 60 分钟" },

        // 显示开关
        new() { Code = "Display.PositiveRate", Name = "显示阳性率", Group = WorkloadGroup.Display, Value = 1m, Unit = "开关", SortOrder = 60, Description = "1 显示，0 隐藏" },
        new() { Code = "Display.Turnaround", Name = "显示报告时效", Group = WorkloadGroup.Display, Value = 1m, Unit = "开关", SortOrder = 61, Description = "1 显示，0 隐藏" },
        new() { Code = "Display.ModalityBreakdown", Name = "显示分类构成", Group = WorkloadGroup.Display, Value = 1m, Unit = "开关", SortOrder = 62, Description = "1 显示，0 隐藏" }
    };

    /// <summary>检查设备的类别代码，报表按这 6 类分项计数。</summary>
    public static readonly string[] ModalityCodes = { "DR", "CT", "MR", "US", "RF", "NM" };

    public static string ModalityCodeLabel(string code) => code switch
    {
        "DR" => "DR",
        "CT" => "CT",
        "MR" => "MR",
        "US" => "超声",
        "RF" => "胃肠",
        "NM" => "核医学",
        _ => code
    };

    /// <summary>把配置项压成 CODE → 数值/开关 的字典，供模板快照与统计取值使用。</summary>
    public static Dictionary<string, WorkloadConfigDto> ToSnapshot(IEnumerable<WorkloadConfigItem> items) =>
        items.ToDictionary(
            i => i.Code,
            i => new WorkloadConfigDto { Value = i.Value, Enabled = i.Enabled });

    public static string ToJson(IEnumerable<WorkloadConfigItem> items) =>
        System.Text.Json.JsonSerializer.Serialize(ToSnapshot(items));
}

/// <summary>模板快照中的单个配置项。</summary>
public class WorkloadConfigDto
{
    public decimal Value { get; set; }
    public bool Enabled { get; set; } = true;
}
