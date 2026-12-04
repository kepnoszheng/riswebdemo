using Microsoft.EntityFrameworkCore;
using RisWebDemo.Data;
using RisWebDemo.Models;
using RisWebDemo.Services;

namespace RisWebDemo.Data;

/// <summary>
/// 首次启动建库并写入演示种子数据。
/// 生产环境应改用 EF Core Migrations，这里用 EnsureCreated 是为了 Demo 开箱即用。
///
/// 数据分两部分：
/// 1) 历史数据（近 8 周）——供工作量报表统计，覆盖多种设备类别、急诊、阳性、会诊、双签、补充/延迟；
/// 2) 今日演示数据——保留少量待办检查与一份待审核报告，用于演示业务流程。
/// 历史数据先插入，Id 更小，因此今日演示数据始终排在列表最前面。
/// </summary>
public static class DbSeeder
{
    public static void Initialize(AppDbContext db)
    {
        db.Database.EnsureCreated();

        SeedUsers(db);
        SeedDepartments(db);
        SeedModalities(db);
        SeedExamItems(db);
        SeedPatients(db);

        SeedHistory(db);

        SeedTodayDemo(db);
        SeedWorkloadConfig(db);
        SeedReportCenter(db);
    }

    // ---------------- 主数据 ----------------

    private static void SeedUsers(AppDbContext db)
    {
        if (db.Users.Any()) return;

        db.Users.AddRange(
            NewUser("admin", "admin123", "系统管理员", UserRole.Admin),
            NewUser("registrar", "123456", "登记员", UserRole.Registrar),
            NewUser("tech", "123456", "放射技师", UserRole.Technician),
            NewUser("doctor", "123456", "赵德明", UserRole.Doctor),
            NewUser("auditor", "123456", "沈志明", UserRole.Auditor),
            // 用于工作量统计的多医生分布
            NewUser("doctor2", "123456", "李静", UserRole.Doctor),
            NewUser("doctor3", "123456", "陈磊", UserRole.Doctor),
            NewUser("doctor4", "123456", "周晓阳", UserRole.Doctor),
            NewUser("auditor2", "123456", "王强", UserRole.Auditor),
            NewUser("auditor3", "123456", "赵敏", UserRole.Auditor));

        db.SaveChanges();
    }

    private static void SeedDepartments(AppDbContext db)
    {
        if (db.Departments.Any()) return;

        db.Departments.AddRange(
            new Department { Name = "内科", Code = "NK" },
            new Department { Name = "外科", Code = "WK" },
            new Department { Name = "急诊科", Code = "JZK" },
            new Department { Name = "骨科", Code = "GK" },
            new Department { Name = "门诊", Code = "MZ" });
        db.SaveChanges();
    }

    private static void SeedModalities(AppDbContext db)
    {
        if (db.Modalities.Any()) return;

        db.Modalities.AddRange(
            new Modality { Name = "DR", Code = "DR" },
            new Modality { Name = "CT", Code = "CT" },
            new Modality { Name = "MR", Code = "MR" },
            new Modality { Name = "超声", Code = "US" },
            new Modality { Name = "数字胃肠", Code = "RF" },
            new Modality { Name = "核医学", Code = "NM" });
        db.SaveChanges();
    }

    private static void SeedExamItems(AppDbContext db)
    {
        if (db.ExamItems.Any()) return;

        var m = db.Modalities.ToDictionary(x => x.Code, x => x.Id);

        db.ExamItems.AddRange(
            new ExamItem { Name = "胸部正位片", Code = "DR-CHEST", BodyPart = "胸部", ModalityId = m["DR"] },
            new ExamItem { Name = "膝关节正侧位", Code = "DR-KNEE", BodyPart = "膝关节", ModalityId = m["DR"] },
            new ExamItem { Name = "腰椎正侧位", Code = "DR-LSPINE", BodyPart = "腰椎", ModalityId = m["DR"] },

            new ExamItem { Name = "胸部CT平扫", Code = "CT-CHEST", BodyPart = "胸部", ModalityId = m["CT"] },
            new ExamItem { Name = "头颅CT平扫", Code = "CT-HEAD", BodyPart = "头颅", ModalityId = m["CT"] },
            new ExamItem { Name = "腹部CT增强", Code = "CT-ABD", BodyPart = "腹部", ModalityId = m["CT"] },

            new ExamItem { Name = "腰椎MR平扫", Code = "MR-LSPINE", BodyPart = "腰椎", ModalityId = m["MR"] },
            new ExamItem { Name = "头颅MR平扫", Code = "MR-HEAD", BodyPart = "头颅", ModalityId = m["MR"] },

            new ExamItem { Name = "腹部超声", Code = "US-ABD", BodyPart = "腹部", ModalityId = m["US"] },
            new ExamItem { Name = "甲状腺超声", Code = "US-THY", BodyPart = "甲状腺", ModalityId = m["US"] },
            new ExamItem { Name = "心脏彩超", Code = "US-HEART", BodyPart = "心脏", ModalityId = m["US"] },

            new ExamItem { Name = "上消化道造影", Code = "RF-UGI", BodyPart = "食管胃", ModalityId = m["RF"] },
            new ExamItem { Name = "钡灌肠", Code = "RF-BE", BodyPart = "结肠", ModalityId = m["RF"] },

            new ExamItem { Name = "全身骨显像", Code = "NM-BONE", BodyPart = "全身", ModalityId = m["NM"] },
            new ExamItem { Name = "甲状腺显像", Code = "NM-THY", BodyPart = "甲状腺", ModalityId = m["NM"] });

        db.SaveChanges();
    }

    private static void SeedPatients(AppDbContext db)
    {
        if (db.Patients.Any()) return;

        // 前 3 位固定患者，用于今日演示流程
        db.Patients.AddRange(
            new Patient
            {
                PatientNo = "P20261201001", Name = "张三", Gender = "男",
                BirthDate = new DateTime(1968, 4, 12), Phone = "13800000001",
                IdCard = "330102196804120011", MedicalRecordNo = "MR001"
            },
            new Patient
            {
                PatientNo = "P20261201002", Name = "李四", Gender = "女",
                BirthDate = new DateTime(1985, 9, 3), Phone = "13800000002",
                IdCard = "330102198509030022", MedicalRecordNo = "MR002"
            },
            new Patient
            {
                PatientNo = "P20261201003", Name = "王五", Gender = "男",
                BirthDate = new DateTime(2012, 2, 20), Phone = "13800000003",
                IdCard = "330102201202200033", MedicalRecordNo = "MR003"
            });

        // 历史数据用的患者池
        string[] surnames = { "赵", "钱", "孙", "周", "吴", "郑", "冯", "陈", "褚", "卫", "蒋", "沈", "韩", "杨", "朱", "秦", "许", "何", "吕", "施" };
        string[] givenNames = { "建国", "秀兰", "志强", "海燕", "国庆", "丽华", "文斌", "玉梅", "小龙", "晓芳", "德明", "素琴", "振宇", "佳怡", "俊杰", "梦瑶" };
        var rnd = new Random(20261204);

        for (var i = 0; i < 27; i++)
        {
            var name = surnames[rnd.Next(surnames.Length)] + givenNames[rnd.Next(givenNames.Length)];
            var birthYear = rnd.Next(1948, 2012);
            db.Patients.Add(new Patient
            {
                PatientNo = $"P2026110{i + 1:D3}",
                Name = name,
                Gender = rnd.Next(2) == 0 ? "男" : "女",
                BirthDate = new DateTime(birthYear, rnd.Next(1, 13), rnd.Next(1, 28)),
                Phone = $"139{rnd.Next(10000000, 99999999)}",
                MedicalRecordNo = $"MR{rnd.Next(100, 999)}"
            });
        }

        db.SaveChanges();
    }

    // ---------------- 历史数据（工作量统计的数据源） ----------------

    /// <summary>近 8 周的已审核报告，用于工作量报表。种子固定，保证每次重建库数据一致。</summary>
    private static void SeedHistory(AppDbContext db)
    {
        if (db.Exams.Any()) return;

        var rnd = new Random(20261204);

        var patients = db.Patients.OrderBy(p => p.Id).ToList();
        var items = db.ExamItems.Include(i => i.Modality).ToList();
        var depts = db.Departments.ToList();
        var doctors = db.Users.Where(u => u.Role == UserRole.Doctor).OrderBy(u => u.Id).ToList();
        var auditors = db.Users.Where(u => u.Role == UserRole.Auditor).OrderBy(u => u.Id).ToList();

        // 设备分布：DR 35% / CT 25% / US 18% / MR 10% / RF 7% / NM 5%
        var bucket = new List<ExamItem>();
        void Fill(string code, int count)
        {
            var list = items.Where(i => i.Modality!.Code == code).ToList();
            for (var i = 0; i < count; i++) bucket.Add(list[i % list.Count]);
        }
        Fill("DR", 35); Fill("CT", 25); Fill("US", 18); Fill("MR", 10); Fill("RF", 7); Fill("NM", 5);

        string[] requestDoctors = { "门诊 王医生", "急诊科 刘医生", "内科 孙医生", "骨科 郑医生", "外科 何医生" };

        var seqByDay = new Dictionary<string, int>();
        var today = DateTime.Today;

        for (var d = 56; d >= 1; d--)
        {
            var date = today.AddDays(-d);
            if (date.DayOfWeek == DayOfWeek.Sunday) continue; // 周日门诊量低，不生成

            var perDay = rnd.Next(1, 4); // 每天 1~3 份

            for (var n = 0; n < perDay; n++)
            {
                var item = bucket[rnd.Next(bucket.Count)];
                var patient = patients[rnd.Next(patients.Count)];
                var dept = depts[rnd.Next(depts.Count)];
                var isEmergency = rnd.NextDouble() < 0.12;
                if (isEmergency) dept = depts.First(x => x.Code == "JZK");

                var dayKey = date.ToString("yyyyMMdd");
                seqByDay.TryGetValue(dayKey, out var seq);
                seq++;
                seqByDay[dayKey] = seq;

                var completedAt = date
                    .AddHours(rnd.Next(8, 18))
                    .AddMinutes(rnd.Next(0, 60));

                // 出报告时长：急诊 15~95 分钟，普通 25~320 分钟
                var turnaround = isEmergency
                    ? rnd.Next(15, 96)
                    : rnd.Next(25, 321);

                var submittedAt = completedAt.AddMinutes(turnaround * 0.7);
                var auditedAt = completedAt.AddMinutes(turnaround);

                var author = doctors[rnd.Next(doctors.Count)];
                var auditor = auditors[rnd.Next(auditors.Count)];

                var exam = new Exam
                {
                    ExamNo = $"EX{dayKey}{seq:D3}",
                    PatientId = patient.Id,
                    ExamItemId = item.Id,
                    ModalityId = item.ModalityId,
                    DepartmentId = dept.Id,
                    BodyPart = item.BodyPart,
                    Priority = isEmergency ? ExamPriority.Urgent : ExamPriority.Normal,
                    IsEmergency = isEmergency,
                    Status = ExamStatus.Audited,
                    ScheduledTime = completedAt.AddMinutes(-20),
                    StartedAt = completedAt.AddMinutes(-15),
                    CompletedAt = completedAt,
                    ClinicalDiagnosis = ClinicalFor(item.BodyPart, rnd),
                    RequestDoctor = requestDoctors[rnd.Next(requestDoctors.Length)],
                    CreatedAt = completedAt.AddHours(-1),
                    PacsPushed = true,
                    StudyInstanceUid = Guid.NewGuid().ToString("N")
                };

                var positive = rnd.NextDouble() < 0.38;
                var kind = rnd.NextDouble() switch
                {
                    < 0.04 => ReportKind.Supplementary,
                    < 0.07 => ReportKind.Delayed,
                    _ => ReportKind.Normal
                };

                var report = new Report
                {
                    Exam = exam,
                    Findings = positive ? PositiveFindings(item.Name) : NegativeFindings(item.Name),
                    Impression = positive ? PositiveImpression(item.Name) : "未见明显异常，建议结合临床。",
                    Status = ReportStatus.Approved,
                    CreatedAt = submittedAt.AddMinutes(-12),
                    SubmittedAt = submittedAt,
                    AuditedAt = auditedAt,
                    AuthorId = author.Id,
                    AuditorId = auditor.Id,
                    IsPositive = positive,
                    Kind = kind,
                    IsConsultation = rnd.NextDouble() < 0.05,
                    IsDoubleSign = rnd.NextDouble() < 0.07,
                    ModifyCount = rnd.NextDouble() switch
                    {
                        < 0.60 => 0,
                        < 0.90 => 1,
                        _ => rnd.Next(2, 4)
                    },
                    WithdrawCount = rnd.NextDouble() < 0.05 ? 1 : 0
                };

                db.Reports.Add(report);
            }
        }

        db.SaveChanges();
    }

    // ---------------- 今日演示数据 ----------------

    private static void SeedTodayDemo(AppDbContext db)
    {
        if (db.Exams.Any(e => e.CreatedAt >= DateTime.Today)) return;

        var p1 = db.Patients.First(p => p.Name == "张三");
        var p2 = db.Patients.First(p => p.Name == "李四");
        var p3 = db.Patients.First(p => p.Name == "王五");
        var chestCt = db.ExamItems.First(i => i.Code == "CT-CHEST");
        var chestDr = db.ExamItems.First(i => i.Code == "DR-CHEST");
        var headCt = db.ExamItems.First(i => i.Code == "CT-HEAD");
        var spineMr = db.ExamItems.First(i => i.Code == "MR-LSPINE");
        var abdUs = db.ExamItems.First(i => i.Code == "US-ABD");
        var deptNk = db.Departments.First(d => d.Name == "内科").Id;
        var deptJzk = db.Departments.First(d => d.Name == "急诊科").Id;
        var deptGk = db.Departments.First(d => d.Name == "骨科").Id;
        var deptWk = db.Departments.First(d => d.Name == "外科").Id;
        var deptMz = db.Departments.First(d => d.Name == "门诊").Id;
        var today = DateTime.Today;
        var prefix = $"EX{today:yyyyMMdd}";
        var doctor = db.Users.First(u => u.Username == "doctor");
        var auditor = db.Users.First(u => u.Username == "auditor");

        db.Exams.AddRange(
            NewExam($"{prefix}001", p1, chestCt, deptNk, ExamPriority.Normal, ExamStatus.Completed,
                today.AddHours(9.5), "咳嗽两周，排除肺部感染", false),
            NewExam($"{prefix}002", p2, headCt, deptJzk, ExamPriority.Urgent, ExamStatus.InProgress,
                today.AddHours(12.5), "外伤后头痛", true),
            NewExam($"{prefix}003", p3, spineMr, deptGk, ExamPriority.Normal, ExamStatus.Scheduled,
                today.AddHours(15.5), "腰痛伴下肢放射痛", false),
            NewExam($"{prefix}004", p2, abdUs, deptWk, ExamPriority.Normal, ExamStatus.Registered,
                null, "右上腹隐痛", false),
            NewExam($"{prefix}005", p1, chestDr, deptMz, ExamPriority.Normal, ExamStatus.Reported,
                today.AddHours(7.5), "常规体检", false));
        db.SaveChanges();

        // 给「已报告」的检查补一份待审核报告，方便演示审核流程
        var reported = db.Exams.First(e => e.ExamNo == $"{prefix}005");
        db.Reports.Add(new Report
        {
            ExamId = reported.Id,
            Findings = "两肺野清晰，肺纹理走行正常。心膈未见异常。",
            Impression = "胸部正位片未见明显异常。",
            Status = ReportStatus.PendingReview,
            SubmittedAt = DateTime.Now.AddHours(-2),
            AuthorId = doctor.Id,
            IsPositive = false
        });
        db.SaveChanges();

        // 一条已审核完成的今日报告，让今日也有可统计的书写量
        var done = db.Exams.First(e => e.ExamNo == $"{prefix}001");
        done.EnsureCompletedTime();
        db.Reports.Add(new Report
        {
            ExamId = done.Id,
            Findings = "两肺纹理增多，右肺下叶见条索状高密度影。",
            Impression = "右肺下叶陈旧性病变可能。",
            Status = ReportStatus.Approved,
            CreatedAt = DateTime.Now.AddHours(-3),
            SubmittedAt = DateTime.Now.AddHours(-2.5),
            AuditedAt = DateTime.Now.AddHours(-2),
            AuthorId = doctor.Id,
            AuditorId = auditor.Id,
            IsPositive = true
        });
        db.SaveChanges();
    }

    private static void SeedWorkloadConfig(AppDbContext db)
    {
        if (!db.WorkloadConfigs.Any())
        {
            db.WorkloadConfigs.AddRange(WorkloadDefaults.Items());
            db.SaveChanges();
        }

        if (!db.WorkloadTemplates.Any())
        {
            db.WorkloadTemplates.Add(new WorkloadTemplate
            {
                Name = "默认口径",
                Description = "按检查类别加权（DR 1.0 / CT 1.2 / MR 1.5 / 超声 0.8 / 胃肠 1.1 / 核医学 1.3），急诊 1.5 倍，普通 240 分钟、急诊 60 分钟时限。",
                ConfigJson = WorkloadDefaults.ToJson(WorkloadDefaults.Items()),
                CreatedAt = DateTime.Now
            });
            db.SaveChanges();
        }
    }

    private static void SeedReportCenter(AppDbContext db)
    {
        if (!db.ReportFields.Any())
        {
            db.ReportFields.AddRange(ReportFieldDefaults.Items().Select(f => new ReportField
            {
                DataSet = "ExamReport",
                Key = f.Key,
                Column = f.Column,
                Label = f.Label,
                Type = f.Type,
                Aggregate = f.Aggregate,
                CanGroup = f.CanGroup,
                CanFilter = f.CanFilter,
                SortOrder = f.SortOrder
            }));
            db.SaveChanges();
        }

        if (!db.ReportDefinitions.Any())
        {
            db.ReportDefinitions.AddRange(ReportFieldDefaults.Templates());
            db.SaveChanges();
        }
    }

    private static User NewUser(string username, string password, string displayName, UserRole role) => new()
    {
        Username = username,
        PasswordHash = PasswordHasher.Hash(password),
        DisplayName = displayName,
        Role = role,
        IsActive = true
    };

    private static Exam NewExam(string examNo, Patient patient, ExamItem item, int departmentId,
        ExamPriority priority, ExamStatus status, DateTime? scheduled, string clinical, bool emergency)
    {
        return new Exam
        {
            ExamNo = examNo,
            PatientId = patient.Id,
            ExamItemId = item.Id,
            ModalityId = item.ModalityId,
            DepartmentId = departmentId,
            BodyPart = item.BodyPart,
            Priority = priority,
            IsEmergency = emergency,
            Status = status,
            ScheduledTime = scheduled,
            ClinicalDiagnosis = clinical,
            RequestDoctor = "门诊医生",
            CreatedAt = DateTime.Today.AddHours(7)
        };
    }

    private static string ClinicalFor(string bodyPart, Random rnd) => bodyPart switch
    {
        "胸部" => rnd.Next(2) == 0 ? "咳嗽咳痰两周" : "体检发现肺部阴影",
        "头颅" => rnd.Next(2) == 0 ? "头痛头晕" : "外伤后意识模糊",
        "腰椎" => "腰痛伴下肢放射痛",
        "腹部" => rnd.Next(2) == 0 ? "腹痛待查" : "腹部包块",
        "膝关节" => "膝关节疼痛活动受限",
        "甲状腺" => "甲状腺结节复查",
        "心脏" => "胸闷气促",
        "食管胃" => "上腹不适反酸",
        "结肠" => "排便习惯改变",
        "全身" => "肿瘤骨转移筛查",
        _ => "常规检查"
    };

    private static string NegativeFindings(string item) => item switch
    {
        "胸部CT平扫" or "胸部正位片" => "两肺野清晰，肺纹理走行正常，未见实质性病变。心影大小形态正常，纵隔居中。",
        "头颅CT平扫" or "头颅MR平扫" => "脑实质密度/信号均匀，未见异常信号灶。脑室系统不大，中线结构居中。",
        "腰椎MR平扫" or "腰椎正侧位" => "腰椎生理曲度存在，椎体序列连续，椎间盘未见明显突出。",
        "腹部超声" or "腹部CT增强" => "肝胆胰脾形态大小正常，实质回声/密度均匀，未见占位。",
        "心脏彩超" => "各房室大小正常，室壁运动协调，瓣膜启闭良好。",
        _ => "检查部位未见明显异常。"
    };

    private static string PositiveFindings(string item) => item switch
    {
        "胸部CT平扫" or "胸部正位片" => "右肺上叶见斑片状高密度影，边界模糊，范围约 2.1×1.6cm。",
        "头颅CT平扫" or "头颅MR平扫" => "左侧基底节区见小片状低密度影，边界欠清，考虑腔隙性梗死。",
        "腰椎MR平扫" => "L4/5 椎间盘向后突出，硬膜囊受压，相应神经根受累。",
        "腹部超声" => "胆囊内见强回声伴声影，考虑胆囊结石。",
        "腹部CT增强" => "肝右叶见类圆形低密度灶，增强后边缘强化，考虑血管瘤可能。",
        "心脏彩超" => "左室舒张功能减低，二尖瓣少量反流。",
        "上消化道造影" => "胃窦部黏膜皱襞增粗，蠕动减弱。",
        "全身骨显像" => "第 5 腰椎、右侧第 6 肋异常放射性浓聚。",
        _ => "检查部位见异常密度/信号影。"
    };

    private static string PositiveImpression(string item) => item switch
    {
        "胸部CT平扫" or "胸部正位片" => "右肺上叶感染性病变可能，建议抗感染治疗后复查。",
        "头颅CT平扫" or "头颅MR平扫" => "左侧基底节区腔隙性脑梗死。",
        "腰椎MR平扫" => "L4/5 椎间盘突出，继发椎管狭窄。",
        "腹部超声" => "胆囊结石。",
        "腹部CT增强" => "肝右叶血管瘤可能。",
        "心脏彩超" => "左室舒张功能减低。",
        "上消化道造影" => "慢性胃炎可能，建议胃镜进一步检查。",
        "全身骨显像" => "多发骨转移可能，建议结合临床。",
        _ => "所见异常，建议进一步检查。"
    };

    /// <summary>把今日已完成检查标记出完成时间，便于时效统计。</summary>
    private static void EnsureCompletedTime(this Exam exam)
    {
        exam.CompletedAt ??= DateTime.Now.AddHours(-3);
        exam.StartedAt ??= DateTime.Now.AddHours(-3.2);
    }
}
