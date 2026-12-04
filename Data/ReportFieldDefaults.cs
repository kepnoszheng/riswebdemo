using RisWebDemo.Models;

namespace RisWebDemo.Data;

/// <summary>
/// 可统计字段的默认清单。
/// 研发在这里加一条记录，设计器里就多一个可勾选的中文维度/指标，不需要改页面代码。
/// Column 是 SQL 表达式，前端永远拿不到它，只能传 Key。
/// </summary>
public static class ReportFieldDefaults
{
    /// <summary>数据集与它的 FROM 子句。新增业务域时在这里加一个数据集即可。</summary>
    public static readonly Dictionary<string, string> DataSets = new()
    {
        ["ExamReport"] = @"
Reports r
JOIN Exams e ON e.Id = r.ExamId
JOIN Patients p ON p.Id = e.PatientId
LEFT JOIN Modalities m ON m.Id = e.ModalityId
LEFT JOIN ExamItems i ON i.Id = e.ExamItemId
LEFT JOIN Departments d ON d.Id = e.DepartmentId
LEFT JOIN Users ua ON ua.Id = r.AuthorId
LEFT JOIN Users ur ON ur.Id = r.AuditorId"
    };

    public static Dictionary<string, string> DataSetNames => new()
    {
        ["ExamReport"] = "检查报告明细（检查 + 报告 + 患者 + 医生）"
    };

    public static List<ReportField> Items() => new()
    {
        // ---------------- 维度 ----------------
        new() { Key = "d.day", Column = "date(r.AuditedAt)", Label = "报告日期", Type = ReportFieldType.Date, CanGroup = true, CanFilter = true, SortOrder = 10 },
        new() { Key = "d.author", Column = "ua.DisplayName", Label = "报告医生", Type = ReportFieldType.Text, CanGroup = true, CanFilter = true, SortOrder = 11 },
        new() { Key = "d.auditor", Column = "ur.DisplayName", Label = "审核医生", Type = ReportFieldType.Text, CanGroup = true, CanFilter = true, SortOrder = 12 },
        new() { Key = "d.modality", Column = "m.Code", Label = "设备类型", Type = ReportFieldType.Text, CanGroup = true, CanFilter = true, SortOrder = 13 },
        new() { Key = "d.dept", Column = "d.Name", Label = "申请科室", Type = ReportFieldType.Text, CanGroup = true, CanFilter = true, SortOrder = 14 },
        new() { Key = "d.item", Column = "i.Name", Label = "检查项目", Type = ReportFieldType.Text, CanGroup = true, SortOrder = 15 },
        new() { Key = "d.bodypart", Column = "e.BodyPart", Label = "检查部位", Type = ReportFieldType.Text, CanGroup = true, SortOrder = 16 },
        new() { Key = "d.gender", Column = "p.Gender", Label = "患者性别", Type = ReportFieldType.Text, CanGroup = true, SortOrder = 17 },
        new() { Key = "d.emergency", Column = "e.IsEmergency", Label = "是否急诊", Type = ReportFieldType.Bool, CanGroup = true, CanFilter = true, SortOrder = 18 },
        new() { Key = "d.positive", Column = "r.IsPositive", Label = "是否阳性", Type = ReportFieldType.Bool, CanGroup = true, SortOrder = 19 },

        // ---------------- 指标 ----------------
        new() { Key = "m.count", Column = "*", Label = "报告数", Type = ReportFieldType.Number, Aggregate = "Count", SortOrder = 30 },
        new() { Key = "m.positive", Column = "r.IsPositive", Label = "阳性数", Type = ReportFieldType.Number, Aggregate = "Sum", SortOrder = 31 },
        new() { Key = "m.emergency", Column = "e.IsEmergency", Label = "急诊数", Type = ReportFieldType.Number, Aggregate = "Sum", SortOrder = 32 },
        new() { Key = "m.consult", Column = "r.IsConsultation", Label = "会诊数", Type = ReportFieldType.Number, Aggregate = "Sum", SortOrder = 33 },
        new() { Key = "m.doublesign", Column = "r.IsDoubleSign", Label = "双签数", Type = ReportFieldType.Number, Aggregate = "Sum", SortOrder = 34 },
        new() { Key = "m.modify", Column = "r.ModifyCount", Label = "修改次数", Type = ReportFieldType.Number, Aggregate = "Sum", SortOrder = 35 },
        new() { Key = "m.withdraw", Column = "r.WithdrawCount", Label = "撤回次数", Type = ReportFieldType.Number, Aggregate = "Sum", SortOrder = 36 },
        new() { Key = "m.turnaround", Column = "(julianday(r.AuditedAt) - julianday(e.CompletedAt)) * 24 * 60", Label = "出报告时长(分)", Type = ReportFieldType.Number, Aggregate = "Avg", SortOrder = 37 }
    };

    /// <summary>默认报表：实施一进系统就有东西可看、可改，不用面对空白页。</summary>
    public static List<ReportDefinition> Templates()
    {
        var now = DateTime.Now;
        return new()
        {
            new ReportDefinition
            {
                Code = "doctor-workload",
                Name = "医生工作量明细",
                Category = "工作量",
                Description = "按报告医生与设备类型统计报告数、阳性数，默认取近 30 天。",
                DefinitionJson = """
                {"dataSet":"ExamReport","dimensions":["d.author","d.modality"],"metrics":[{"column":"m.count","agg":"Count","label":"报告数"},{"column":"m.positive","agg":"Sum","label":"阳性数"}],"filters":[{"column":"d.day","op":"Between","param":"date"}],"orderBy":"m.count desc"}
                """,
                IsPublished = true,
                CreatedAt = now,
                UpdatedAt = now
            },
            new ReportDefinition
            {
                Code = "dept-volume",
                Name = "申请科室开单量",
                Category = "运营",
                Description = "按申请科室统计开单量与急诊占比。",
                DefinitionJson = """
                {"dataSet":"ExamReport","dimensions":["d.dept"],"metrics":[{"column":"m.count","agg":"Count","label":"报告数"},{"column":"m.emergency","agg":"Sum","label":"急诊数"}],"filters":[{"column":"d.day","op":"Between","param":"date"}],"orderBy":"m.count desc"}
                """,
                IsPublished = true,
                CreatedAt = now,
                UpdatedAt = now
            },
            new ReportDefinition
            {
                Code = "turnaround",
                Name = "报告时效分析",
                Category = "质控",
                Description = "按设备类型统计平均出报告时长，用于评估报告时效。",
                DefinitionJson = """
                {"dataSet":"ExamReport","dimensions":["d.modality"],"metrics":[{"column":"m.count","agg":"Count","label":"报告数"},{"column":"m.turnaround","agg":"Avg","label":"平均出报告时长(分)"}],"filters":[{"column":"d.day","op":"Between","param":"date"}],"orderBy":"m.count desc"}
                """,
                IsPublished = true,
                CreatedAt = now,
                UpdatedAt = now
            },
            new ReportDefinition
            {
                Code = "doctor-workload-sql",
                Name = "医生工作量（SQL 版）",
                Category = "工作量",
                Description = "同样一张表，但由实施直接写 SQL 实现，演示 SQL 模式。",
                Mode = ReportMode.Sql,
                SqlText = """
                    -- 医生工作量：报告数 / 阳性数 / 平均出报告时长
                    SELECT ua.DisplayName                              AS 报告医生,
                           COUNT(*)                                    AS 报告数,
                           SUM(r.IsPositive)                           AS 阳性数,
                           ROUND(AVG((julianday(r.AuditedAt) - julianday(e.CompletedAt)) * 1440), 1) AS 平均出报告时长_分
                    FROM Reports r
                    JOIN Exams e       ON e.Id  = r.ExamId
                    LEFT JOIN Users ua ON ua.Id = r.AuthorId
                    WHERE r.Status = 2
                      AND date(r.AuditedAt) BETWEEN @from AND @to
                    GROUP BY ua.DisplayName
                    ORDER BY 报告数 DESC
                    """,
                ParamJson = """[{"name":"from","label":"开始日期","type":"date","default":"-30"},{"name":"to","label":"结束日期","type":"date","default":"today"}]""",
                IsPublished = true,
                CreatedAt = now,
                UpdatedAt = now
            }
        };
    }
}
