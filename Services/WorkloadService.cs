using Microsoft.EntityFrameworkCore;
using RisWebDemo.Data;
using RisWebDemo.Models;

namespace RisWebDemo.Services;

/// <summary>单个医生的工作量行。书写与审核各自一份，不合并。</summary>
public class DoctorWorkload
{
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>报告数（书写表＝书写份数；审核表＝审核份数）。</summary>
    public int Total { get; set; }

    public int Emergency { get; set; }
    public int Positive { get; set; }
    public int Consultation { get; set; }
    public int DoubleSign { get; set; }
    public int Modify { get; set; }
    public int Withdraw { get; set; }
    public int Supplementary { get; set; }
    public int Delayed { get; set; }
    public int Overtime { get; set; }
    public int EmergencyOvertime { get; set; }

    /// <summary>平均出报告时长（分钟）：书写表按报告发布时长，审核表按审核时长。</summary>
    public double AvgMinutes { get; set; }

    /// <summary>加权工作量得分。</summary>
    public decimal Score { get; set; }

    /// <summary>各检查类别的报告份数。</summary>
    public Dictionary<string, int> ByModality { get; set; } = new();

    public decimal PositiveRate => Total == 0 ? 0 : Math.Round((decimal)Positive / Total * 100, 1);
}

/// <summary>检查类别构成。</summary>
public class ModalityStat
{
    public string Code { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public int Count { get; set; }
    public decimal Weight { get; set; }
    public decimal Percent { get; set; }
}

/// <summary>全院汇总指标。</summary>
public class WorkloadTotals
{
    public int Reports { get; set; }
    public int EmergencyReports { get; set; }
    public int Positive { get; set; }
    public decimal PositiveRate { get; set; }
    public double AvgTurnaround { get; set; }
    public int Overtime { get; set; }
    public int EmergencyOvertime { get; set; }
    public int Modify { get; set; }
    public int Withdraw { get; set; }
    public int Consultation { get; set; }
    public int DoubleSign { get; set; }
    public int Supplementary { get; set; }
    public int Delayed { get; set; }
    public decimal WriteScore { get; set; }
    public decimal ReviewScore { get; set; }
    public int WriterCount { get; set; }
    public int ReviewerCount { get; set; }
}

/// <summary>一次报表生成的完整结果。</summary>
public class WorkloadReport
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }

    /// <summary>报告书写工作量，按书写医生归集。</summary>
    public List<DoctorWorkload> Writers { get; set; } = new();

    /// <summary>报告审核工作量，按审核医生归集，与书写量分开统计。</summary>
    public List<DoctorWorkload> Reviewers { get; set; } = new();

    public List<ModalityStat> Modalities { get; set; } = new();
    public WorkloadTotals Totals { get; set; } = new();
    public Dictionary<string, WorkloadConfigDto> Config { get; set; } = new();
    public string TemplateName { get; set; } = string.Empty;

    public bool ShowPositiveRate => Flag("Display.PositiveRate");
    public bool ShowTurnaround => Flag("Display.Turnaround");
    public bool ShowModality => Flag("Display.ModalityBreakdown");

    public decimal Get(string code, decimal fallback = 0m) =>
        Config.TryGetValue(code, out var dto) ? dto.Value : fallback;

    public bool Flag(string code, bool fallback = true) =>
        Config.TryGetValue(code, out var dto) ? dto.Value != 0 && dto.Enabled : fallback;

    public decimal NormalThreshold => Get("Threshold.NormalMinutes", 240m);
    public decimal EmergencyThreshold => Get("Threshold.EmergencyMinutes", 60m);
}

/// <summary>
/// 工作量统计服务。
/// 口径：区间内「已审核通过」的报告，书写量按书写医生归集，审核量按审核医生归集，
/// 两者分别计分、分别出表，不做合并求和。
/// </summary>
public class WorkloadService
{
    private readonly AppDbContext _db;
    private readonly AuditService _audit;

    public WorkloadService(AppDbContext db, AuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    // ---------------- 配置 ----------------

    public List<WorkloadConfigItem> ConfigItems() =>
        _db.WorkloadConfigs.OrderBy(c => c.SortOrder).ThenBy(c => c.Id).ToList();

    public Dictionary<string, WorkloadConfigDto> ConfigSnapshot() =>
        WorkloadDefaults.ToSnapshot(ConfigItems());

    public void SaveValues(IDictionary<string, decimal> values, ISet<string> enabledCodes)
    {
        var items = _db.WorkloadConfigs.ToList();
        foreach (var item in items)
        {
            if (values.TryGetValue(item.Code, out var v)) item.Value = v;
            item.Enabled = enabledCodes.Contains(item.Code);
        }
        _db.SaveChanges();
        _audit.Log("修改工作量口径", $"更新配置项 {items.Count} 个");
    }

    public void ResetDefaults()
    {
        var items = _db.WorkloadConfigs.ToList();
        var defaults = WorkloadDefaults.Items().ToDictionary(d => d.Code);

        foreach (var item in items)
        {
            if (!defaults.TryGetValue(item.Code, out var def)) continue;
            item.Value = def.Value;
            item.Enabled = def.Enabled;
        }
        _db.SaveChanges();
        _audit.Log("恢复工作量默认口径", "全部配置项已恢复默认值");
    }

    // ---------------- 模板 ----------------

    public List<WorkloadTemplate> Templates() =>
        _db.WorkloadTemplates.OrderByDescending(t => t.Id).ToList();

    public void SaveTemplate(string name, string? description)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new BusinessException("模板名称不能为空。");

        var snapshot = WorkloadDefaults.ToJson(ConfigItems());
        _db.WorkloadTemplates.Add(new WorkloadTemplate
        {
            Name = name.Trim(),
            Description = description?.Trim() ?? string.Empty,
            ConfigJson = snapshot,
            CreatedAt = DateTime.Now
        });
        _db.SaveChanges();
        _audit.Log("保存报表模板", name.Trim());
    }

    public void ApplyTemplate(int templateId)
    {
        var tpl = _db.WorkloadTemplates.FirstOrDefault(t => t.Id == templateId)
            ?? throw new BusinessException("模板不存在。");

        var snapshot = System.Text.Json.JsonSerializer
            .Deserialize<Dictionary<string, WorkloadConfigDto>>(tpl.ConfigJson);

        if (snapshot is null || snapshot.Count == 0)
            throw new BusinessException("模板内容为空，无法套用。");

        foreach (var item in _db.WorkloadConfigs.ToList())
        {
            if (!snapshot.TryGetValue(item.Code, out var dto)) continue;
            item.Value = dto.Value;
            item.Enabled = dto.Enabled;
        }
        _db.SaveChanges();
        _audit.Log("套用报表模板", tpl.Name);
    }

    public void DeleteTemplate(int templateId)
    {
        var tpl = _db.WorkloadTemplates.FirstOrDefault(t => t.Id == templateId)
            ?? throw new BusinessException("模板不存在。");

        _db.WorkloadTemplates.Remove(tpl);
        _db.SaveChanges();
        _audit.Log("删除报表模板", tpl.Name);
    }

    // ---------------- 统计 ----------------

    public WorkloadReport Build(DateTime from, DateTime to)
    {
        if (to < from)
            throw new BusinessException("结束日期不能早于开始日期。");

        var fromTs = from.Date;
        var toTs = to.Date.AddDays(1);

        var reports = _db.Reports
            .Include(r => r.Exam)!.ThenInclude(e => e!.Modality)
            .Where(r => r.Status == ReportStatus.Approved
                        && r.AuditedAt != null
                        && r.AuditedAt >= fromTs && r.AuditedAt < toTs)
            .ToList();

        var snapshot = ConfigSnapshot();

        var report = new WorkloadReport
        {
            From = fromTs,
            To = to.Date,
            Config = snapshot,
            TemplateName = MatchTemplateName(snapshot)
        };

        decimal W(string code, decimal fallback) => snapshot.TryGetValue(code, out var d) ? d.Value : fallback;

        // 审核表用的基础权重与急诊系数（审核分不含书写侧的修改/撤回扣分）
        var reviewBase = W("Weight.Review", 1.0m);
        var emergencyFactor = W("Factor.Emergency", 1.5m);

        var writeRows = new Dictionary<int, DoctorWorkload>();
        var reviewRows = new Dictionary<int, DoctorWorkload>();
        var modalityCounts = WorkloadDefaults.ModalityCodes.ToDictionary(c => c, _ => 0);

        var totals = new WorkloadTotals();
        double minutesSum = 0;

        foreach (var r in reports)
        {
            var exam = r.Exam;
            var code = exam?.Modality?.Code ?? "DR";
            var isEmergency = exam?.IsEmergency ?? false;
            var completed = exam?.CompletedAt ?? r.SubmittedAt ?? r.CreatedAt;
            var minutes = Math.Max(0, ((r.AuditedAt ?? completed) - completed).TotalMinutes);

            var limit = isEmergency
                ? (double)W("Threshold.EmergencyMinutes", 60m)
                : (double)W("Threshold.NormalMinutes", 240m);
            var overtime = minutes > limit;

            // ---- 书写侧计分：分类权重 × 急诊系数 + 会诊/双签加分 − 修改/撤回/超时扣分
            var baseWeight = W("Weight." + code, 1.0m);
            var score = baseWeight;
            if (isEmergency) score *= emergencyFactor;
            if (r.IsConsultation) score += W("Bonus.Consultation", 0.5m);
            if (r.IsDoubleSign) score += W("Bonus.DoubleSign", 0.3m);
            score -= r.ModifyCount * W("Penalty.Modify", 0.2m);
            score -= r.WithdrawCount * W("Penalty.Withdraw", 0.5m);
            if (overtime) score -= W("Penalty.Overtime", 0.1m);
            if (score < 0) score = 0;

            // ---- 审核侧计分：审核基础权重 × 急诊系数
            var reviewScore = reviewBase * (isEmergency ? emergencyFactor : 1m);

            if (r.AuthorId is { } authorId)
            {
                var row = GetOrAdd(writeRows, authorId);
                Accumulate(row, r, code, isEmergency, overtime, minutes);
                row.Score += score;
            }

            if (r.AuditorId is { } auditorId)
            {
                var row = GetOrAdd(reviewRows, auditorId);
                Accumulate(row, r, code, isEmergency, overtime, minutes);
                row.Score += reviewScore;
            }

            // ---- 全院汇总
            totals.Reports++;
            if (isEmergency) totals.EmergencyReports++;
            if (r.IsPositive) totals.Positive++;
            if (overtime)
            {
                totals.Overtime++;
                if (isEmergency) totals.EmergencyOvertime++;
            }
            totals.Modify += r.ModifyCount;
            totals.Withdraw += r.WithdrawCount;
            if (r.IsConsultation) totals.Consultation++;
            if (r.IsDoubleSign) totals.DoubleSign++;
            if (r.Kind == ReportKind.Supplementary) totals.Supplementary++;
            if (r.Kind == ReportKind.Delayed) totals.Delayed++;

            minutesSum += minutes;
            if (modalityCounts.ContainsKey(code)) modalityCounts[code]++;
        }

        // 医生姓名回填
        var names = _db.Users.ToDictionary(u => u.Id, u => u.DisplayName);
        report.Writers = writeRows.Values
            .OrderByDescending(r => r.Score).ThenByDescending(r => r.Total)
            .ToList();
        report.Reviewers = reviewRows.Values
            .OrderByDescending(r => r.Score).ThenByDescending(r => r.Total)
            .ToList();

        foreach (var row in report.Writers.Concat(report.Reviewers))
        {
            if (names.TryGetValue(row.UserId, out var n)) row.Name = n;
            row.AvgMinutes = row.Total == 0 ? 0 : Math.Round(row.AvgMinutes / row.Total, 0);
        }

        totals.WriterCount = report.Writers.Count;
        totals.ReviewerCount = report.Reviewers.Count;
        totals.WriteScore = report.Writers.Sum(r => r.Score);
        totals.ReviewScore = report.Reviewers.Sum(r => r.Score);
        totals.AvgTurnaround = reports.Count == 0 ? 0 : Math.Round(minutesSum / reports.Count, 0);
        totals.PositiveRate = totals.Reports == 0
            ? 0
            : Math.Round((decimal)totals.Positive / totals.Reports * 100, 1);

        var grandTotal = modalityCounts.Values.Sum();
        report.Modalities = WorkloadDefaults.ModalityCodes.Select(c => new ModalityStat
        {
            Code = c,
            Label = WorkloadDefaults.ModalityCodeLabel(c),
            Count = modalityCounts[c],
            Weight = W("Weight." + c, 1.0m),
            Percent = grandTotal == 0 ? 0 : Math.Round((decimal)modalityCounts[c] / grandTotal * 100, 1)
        }).ToList();

        report.Totals = totals;
        return report;
    }

    /// <summary>把单条报告计入医生行。用累加方式记录时长，最后再除总数。</summary>
    private static void Accumulate(DoctorWorkload row, Report r, string code, bool isEmergency, bool overtime, double minutes)
    {
        row.Total++;
        if (isEmergency) row.Emergency++;
        if (r.IsPositive) row.Positive++;
        if (r.IsConsultation) row.Consultation++;
        if (r.IsDoubleSign) row.DoubleSign++;
        if (overtime)
        {
            row.Overtime++;
            if (isEmergency) row.EmergencyOvertime++;
        }
        row.Modify += r.ModifyCount;
        row.Withdraw += r.WithdrawCount;
        if (r.Kind == ReportKind.Supplementary) row.Supplementary++;
        if (r.Kind == ReportKind.Delayed) row.Delayed++;
        row.AvgMinutes += minutes;

        row.ByModality.TryGetValue(code, out var c);
        row.ByModality[code] = c + 1;
    }

    private static DoctorWorkload GetOrAdd(Dictionary<int, DoctorWorkload> map, int userId)
    {
        if (map.TryGetValue(userId, out var row)) return row;
        row = new DoctorWorkload { UserId = userId };
        map[userId] = row;
        return row;
    }

    /// <summary>
    /// 当前口径对应哪个模板：与模板快照逐项比对，完全一致才算该模板，否则视为自定义口径。
    /// 这样报表上显示的口径名始终与实际计算所用参数一致。
    /// </summary>
    private string MatchTemplateName(Dictionary<string, WorkloadConfigDto> current)
    {
        foreach (var tpl in _db.WorkloadTemplates.OrderByDescending(t => t.Id).ToList())
        {
            Dictionary<string, WorkloadConfigDto>? snap;
            try
            {
                snap = System.Text.Json.JsonSerializer
                    .Deserialize<Dictionary<string, WorkloadConfigDto>>(tpl.ConfigJson);
            }
            catch
            {
                continue;
            }

            if (snap is null || snap.Count != current.Count) continue;

            var same = snap.All(kv =>
                current.TryGetValue(kv.Key, out var cur)
                && cur.Value == kv.Value.Value
                && cur.Enabled == kv.Value.Enabled);

            if (same) return tpl.Name;
        }

        return "自定义口径";
    }

    /// <summary>导出 CSV 用：书写与审核分两张表拼接，中间留空行。</summary>
    public string ToCsv(WorkloadReport r)
    {
        var sb = new System.Text.StringBuilder();
        var modalityCodes = WorkloadDefaults.ModalityCodes;

        sb.AppendLine($"工作量统计,{r.From:yyyy-MM-dd} 至 {r.To:yyyy-MM-dd}");
        sb.AppendLine($"口径模板,{r.TemplateName}");
        sb.AppendLine();

        sb.Append("【报告书写量】按书写医生统计").AppendLine();
        sb.Append("医生,报告数,急诊,阳性数,阳性率");
        foreach (var c in modalityCodes) sb.Append(',').Append(WorkloadDefaults.ModalityCodeLabel(c));
        sb.AppendLine(",会诊,双签,修改次数,撤回次数,补充,延迟,超时,急诊超时,平均时长(分),加权分");
        foreach (var row in r.Writers)
        {
            sb.Append($"{row.Name},{row.Total},{row.Emergency},{row.Positive},{row.PositiveRate}%");
            foreach (var c in modalityCodes)
            {
                row.ByModality.TryGetValue(c, out var n);
                sb.Append(',').Append(n);
            }
            sb.AppendLine($",{row.Consultation},{row.DoubleSign},{row.Modify},{row.Withdraw},{row.Supplementary},{row.Delayed},{row.Overtime},{row.EmergencyOvertime},{row.AvgMinutes},{row.Score:0.##}");
        }
        sb.AppendLine();

        sb.Append("【报告审核量】按审核医生统计（不与书写量合并）").AppendLine();
        sb.AppendLine("医生,审核数,急诊审核,平均时长(分),超时,加权分");
        foreach (var row in r.Reviewers)
            sb.AppendLine($"{row.Name},{row.Total},{row.Emergency},{row.AvgMinutes},{row.Overtime},{row.Score:0.##}");

        sb.AppendLine();
        sb.AppendLine("【全院指标】");
        sb.AppendLine($"已发布报告,{r.Totals.Reports}");
        sb.AppendLine($"急诊报告,{r.Totals.EmergencyReports}");
        sb.AppendLine($"阳性报告,{r.Totals.Positive}");
        sb.AppendLine($"阳性率,{r.Totals.PositiveRate}%");
        sb.AppendLine($"平均出报告时长(分),{r.Totals.AvgTurnaround}");
        sb.AppendLine($"超时报告,{r.Totals.Overtime}");
        sb.AppendLine($"急诊超时,{r.Totals.EmergencyOvertime}");
        sb.AppendLine($"报告修改次数,{r.Totals.Modify}");
        sb.AppendLine($"撤回重发,{r.Totals.Withdraw}");
        sb.AppendLine($"会诊例数,{r.Totals.Consultation}");
        sb.AppendLine($"双签报告,{r.Totals.DoubleSign}");
        sb.AppendLine($"补充报告,{r.Totals.Supplementary}");
        sb.AppendLine($"延迟报告,{r.Totals.Delayed}");

        return sb.ToString();
    }
}
