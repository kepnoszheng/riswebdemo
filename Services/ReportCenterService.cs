using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using RisWebDemo.Data;
using RisWebDemo.Models;

namespace RisWebDemo.Services;

/// <summary>
/// 动态报表核心：把「维度 + 指标 + 筛选」翻译成 SQL 执行。
/// 前端只能提交字段 Key，SQL 表达式全部来自 ReportFields 元数据表，天然防注入。
/// </summary>
public class ReportCenterService
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _cfg;
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public ReportCenterService(AppDbContext db, IConfiguration cfg)
    {
        _db = db;
        _cfg = cfg;
    }

    // ---------------- 元数据 ----------------

    public List<ReportField> Fields(string dataSet = "ExamReport") =>
        _db.ReportFields.Where(f => f.DataSet == dataSet).OrderBy(f => f.SortOrder).ToList();

    public List<ReportField> GroupFields(string dataSet = "ExamReport") =>
        Fields(dataSet).Where(f => f.CanGroup).ToList();

    public List<ReportField> MetricFields(string dataSet = "ExamReport") =>
        Fields(dataSet).Where(f => !string.IsNullOrWhiteSpace(f.Aggregate)).ToList();

    public List<ReportField> FilterFields(string dataSet = "ExamReport") =>
        Fields(dataSet).Where(f => f.CanFilter).ToList();

    // ---------------- 序列化 ----------------

    public ReportQuery Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new ReportQuery();
        try { return JsonSerializer.Deserialize<ReportQuery>(json, JsonOpts) ?? new ReportQuery(); }
        catch { return new ReportQuery(); }
    }

    public string Serialize(ReportQuery q) => JsonSerializer.Serialize(q, JsonOpts);

    // ---------------- 执行 ----------------

    public ReportResult Execute(ReportQuery q, IDictionary<string, string?> raw)
    {
        if (!ReportFieldDefaults.DataSets.TryGetValue(q.DataSet, out var from))
            throw new BusinessException($"未知数据集：{q.DataSet}");

        var all = Fields(q.DataSet);
        var byKey = all.ToDictionary(f => f.Key);

        // 维度
        var dims = new List<ReportField>();
        foreach (var key in q.Dimensions.Distinct())
        {
            if (!byKey.TryGetValue(key, out var f) || !f.CanGroup)
                throw new BusinessException($"维度不可用：{key}");
            dims.Add(f);
        }

        // 指标
        var mets = new List<(ReportField Field, ReportMetric Metric, string Alias)>();
        foreach (var m in q.Metrics)
        {
            if (!byKey.TryGetValue(m.Column, out var f) || string.IsNullOrWhiteSpace(f.Aggregate))
                throw new BusinessException($"指标不可用：{m.Column}");
            var agg = NormalizeAgg(m.Agg, f.Aggregate);
            mets.Add((f, m, string.IsNullOrWhiteSpace(m.Label) ? AutoLabel(f, agg) : m.Label!));
        }

        if (dims.Count == 0 && mets.Count == 0)
            throw new BusinessException("至少选择一个分组维度或统计指标");

        // SELECT
        var selectParts = new List<string>();
        selectParts.AddRange(dims.Select(f => $"{f.Column} AS \"{Escape(f.Label)}\""));
        selectParts.AddRange(mets.Select(x => $"{AggExpr(x.Field, x.Metric.Agg)} AS \"{Escape(x.Alias)}\""));

        // WHERE
        var wheres = new List<string>();
        var parms = new List<(string Name, object? Value)>();
        var used = new Dictionary<string, string>();
        int pi = 0;

        foreach (var flt in q.Filters)
        {
            if (!byKey.TryGetValue(flt.Column, out var f) || !f.CanFilter) continue;

            var param = string.IsNullOrWhiteSpace(flt.Param)
                ? flt.Column.Split('.').Last()
                : flt.Param!;

            if (f.Type == ReportFieldType.Date || string.Equals(flt.Op, "Between", StringComparison.OrdinalIgnoreCase))
            {
                var fromVal = Get(raw, param + "_from");
                var toVal = Get(raw, param + "_to");
                if (string.IsNullOrWhiteSpace(fromVal) && string.IsNullOrWhiteSpace(toVal)) continue;

                if (DateTime.TryParse(fromVal, out var dFrom))
                {
                    wheres.Add($"{f.Column} >= @p{pi}");
                    parms.Add(($"@p{pi}", dFrom.ToString("yyyy-MM-dd")));
                    used[param + "_from"] = dFrom.ToString("yyyy-MM-dd");
                    pi++;
                }
                if (DateTime.TryParse(toVal, out var dTo))
                {
                    wheres.Add($"{f.Column} < @p{pi}");
                    parms.Add(($"@p{pi}", dTo.AddDays(1).ToString("yyyy-MM-dd")));
                    used[param + "_to"] = dTo.ToString("yyyy-MM-dd");
                    pi++;
                }
            }
            else if (f.Type == ReportFieldType.Bool)
            {
                var v = Get(raw, param);
                if (string.IsNullOrWhiteSpace(v)) continue;
                wheres.Add($"{f.Column} = @p{pi}");
                parms.Add(($"@p{pi}", v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase) ? 1 : 0));
                used[param] = v;
                pi++;
            }
            else
            {
                var v = Get(raw, param);
                if (string.IsNullOrWhiteSpace(v)) continue;
                wheres.Add($"{f.Column} LIKE @p{pi}");
                parms.Add(($"@p{pi}", "%" + v + "%"));
                used[param] = v;
                pi++;
            }
        }

        // ORDER BY
        string orderBy = "";
        if (mets.Count > 0)
        {
            var key = (q.OrderBy ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var target = mets.FirstOrDefault(x => x.Field.Key == (key.Length > 0 ? key[0] : ""));
            if (target.Alias is null) target = mets[0];
            var dir = key.Length > 1 && key[1].Equals("asc", StringComparison.OrdinalIgnoreCase) ? "ASC" : "DESC";
            orderBy = $" ORDER BY \"{Escape(target.Alias)}\" {dir}";
        }

        var sql = new StringBuilder();
        sql.Append("SELECT ").Append(string.Join(", ", selectParts));
        sql.Append(" FROM ").Append(from.Trim());
        if (wheres.Count > 0) sql.Append(" WHERE ").Append(string.Join(" AND ", wheres));
        if (dims.Count > 0) sql.Append(" GROUP BY ").Append(string.Join(", ", dims.Select(f => f.Column)));
        sql.Append(orderBy);
        sql.Append(" LIMIT 5000");

        var result = new ReportResult
        {
            Sql = sql.ToString(),
            Columns = dims.Select(f => f.Label).Concat(mets.Select(x => x.Alias)).ToList(),
            Parameters = used
        };

        var types = dims.Select(f => f.Type).Concat(mets.Select(_ => ReportFieldType.Number)).ToList();

        var connStr = _cfg.GetConnectionString("ReportReadOnly");
        if (string.IsNullOrWhiteSpace(connStr))
            connStr = (_cfg.GetConnectionString("Default") ?? "Data Source=ris.db") + ";Mode=ReadOnly";

        try
        {
            using var conn = new SqliteConnection(connStr);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = result.Sql;
            cmd.CommandTimeout = 15;
            foreach (var (name, value) in parms)
                cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);

            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var row = new object?[result.Columns.Count];
                for (int i = 0; i < row.Length; i++)
                {
                    if (reader.IsDBNull(i)) { row[i] = null; continue; }
                    var val = reader.GetValue(i);
                    if (i < types.Count && types[i] == ReportFieldType.Bool)
                        row[i] = Convert.ToInt32(val) != 0 ? "是" : "否";
                    else if (val is double dbl) row[i] = Math.Round(dbl, 1);
                    else row[i] = val;
                }
                result.Rows.Add(row);
            }
        }
        catch (SqliteException ex)
        {
            throw new BusinessException($"SQL 执行失败：{ex.Message}");
        }

        if (result.Rows.Count >= 5000) result.Truncated = true;
        return result;
    }

    // ---------------- 导出 ----------------

    public string ToCsv(ReportResult result)
    {
        var sb = new StringBuilder();
        sb.Append('\uFEFF');
        sb.AppendLine(string.Join(",", result.Columns.Select(Csv)));
        foreach (var row in result.Rows)
            sb.AppendLine(string.Join(",", row.Select(v => Csv(v?.ToString() ?? ""))));
        return sb.ToString();
    }

    private static string Csv(string s) =>
        s.Contains(',') || s.Contains('"') || s.Contains('\n') ? $"\"{s.Replace("\"", "\"\"")}\"" : s;

    // ---------------- 报表定义维护 ----------------

    public List<ReportDefinition> ListAll() =>
        _db.ReportDefinitions.OrderBy(d => d.Category).ThenBy(d => d.Name).ToList();

    public List<ReportDefinition> ListPublished() =>
        _db.ReportDefinitions.Where(d => d.IsPublished).OrderBy(d => d.Category).ThenBy(d => d.Name).ToList();

    public ReportDefinition? Get(string code) =>
        _db.ReportDefinitions.FirstOrDefault(d => d.Code == code);

    public ReportDefinition? GetById(int id) =>
        _db.ReportDefinitions.FirstOrDefault(d => d.Id == id);

    public ReportDefinition Save(ReportDefinition def, int userId)
    {
        var exist = _db.ReportDefinitions.FirstOrDefault(d => d.Code == def.Code && d.Id != def.Id);
        if (exist != null && exist.Id != def.Id)
            throw new BusinessException($"报表编码已存在：{def.Code}");

        if (def.Id == 0)
        {
            def.CreatedBy = userId;
            def.CreatedAt = DateTime.Now;
            def.UpdatedAt = DateTime.Now;
            _db.ReportDefinitions.Add(def);
        }
        else
        {
            var db = _db.ReportDefinitions.First(d => d.Id == def.Id);
            db.Code = def.Code;
            db.Name = def.Name;
            db.Category = def.Category;
            db.DataSet = def.DataSet;
            db.Description = def.Description;
            db.DefinitionJson = def.DefinitionJson;
            db.IsPublished = def.IsPublished;
            db.UpdatedAt = DateTime.Now;
        }
        _db.SaveChanges();
        return def;
    }

    public void Delete(int id)
    {
        var def = _db.ReportDefinitions.FirstOrDefault(d => d.Id == id);
        if (def == null) return;
        _db.ReportDefinitions.Remove(def);
        _db.SaveChanges();
    }

    public void SetPublished(int id, bool published)
    {
        var def = _db.ReportDefinitions.FirstOrDefault(d => d.Id == id);
        if (def == null) return;
        def.IsPublished = published;
        def.UpdatedAt = DateTime.Now;
        _db.SaveChanges();
    }

    // ---------------- 私有 ----------------

    private static string? Get(IDictionary<string, string?> raw, string key) =>
        raw.TryGetValue(key, out var v) ? v : null;

    private static string Escape(string s) => s.Replace("\"", "\"\"");

    private static string NormalizeAgg(string agg, string allowed)
    {
        var list = allowed.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var hit = list.FirstOrDefault(a => a.Equals(agg, StringComparison.OrdinalIgnoreCase));
        return hit ?? list[0];
    }

    private static string AggExpr(ReportField f, string agg)
    {
        agg = agg.ToLowerInvariant();
        return agg switch
        {
            "count" => f.Column == "*" ? "COUNT(*)" : $"COUNT({f.Column})",
            "sum" => $"SUM({f.Column})",
            "avg" => $"ROUND(AVG({f.Column}), 1)",
            "max" => $"MAX({f.Column})",
            "min" => $"MIN({f.Column})",
            _ => "COUNT(*)"
        };
    }

    private static string AutoLabel(ReportField f, string agg) => agg.ToLowerInvariant() switch
    {
        "avg" => $"平均{f.Label}",
        "max" => $"{f.Label}最大值",
        "min" => $"{f.Label}最小值",
        _ => f.Label
    };
}
