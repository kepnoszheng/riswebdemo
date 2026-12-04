using Microsoft.EntityFrameworkCore;
using RisWebDemo.Data;
using RisWebDemo.Models;
using RisWebDemo.Services;

namespace RisWebDemo.Data;

/// <summary>
/// 首次启动建库并写入演示种子数据。
/// 生产环境应改用 EF Core Migrations，这里用 EnsureCreated 是为了 Demo 开箱即用。
/// </summary>
public static class DbSeeder
{
    public static void Initialize(AppDbContext db)
    {
        db.Database.EnsureCreated();

        if (!db.Users.Any())
        {
            db.Users.AddRange(
                NewUser("admin", "admin123", "系统管理员", UserRole.Admin),
                NewUser("registrar", "123456", "登记员", UserRole.Registrar),
                NewUser("tech", "123456", "放射技师", UserRole.Technician),
                NewUser("doctor", "123456", "诊断医生", UserRole.Doctor),
                NewUser("auditor", "123456", "审核医生", UserRole.Auditor));
            db.SaveChanges();
        }

        if (!db.Departments.Any())
        {
            db.Departments.AddRange(
                new Department { Name = "内科", Code = "NK" },
                new Department { Name = "外科", Code = "WK" },
                new Department { Name = "急诊科", Code = "JZK" },
                new Department { Name = "骨科", Code = "GK" },
                new Department { Name = "门诊", Code = "MZ" });
            db.SaveChanges();
        }

        if (!db.Modalities.Any())
        {
            db.Modalities.AddRange(
                new Modality { Name = "DR", Code = "DR" },
                new Modality { Name = "CT", Code = "CT" },
                new Modality { Name = "MR", Code = "MR" },
                new Modality { Name = "超声", Code = "US" });
            db.SaveChanges();
        }

        if (!db.ExamItems.Any())
        {
            var dr = db.Modalities.First(m => m.Code == "DR").Id;
            var ct = db.Modalities.First(m => m.Code == "CT").Id;
            var mr = db.Modalities.First(m => m.Code == "MR").Id;
            var us = db.Modalities.First(m => m.Code == "US").Id;

            db.ExamItems.AddRange(
                new ExamItem { Name = "胸部正位片", Code = "DR-CHEST", BodyPart = "胸部", ModalityId = dr },
                new ExamItem { Name = "胸部CT平扫", Code = "CT-CHEST", BodyPart = "胸部", ModalityId = ct },
                new ExamItem { Name = "头颅CT平扫", Code = "CT-HEAD", BodyPart = "头颅", ModalityId = ct },
                new ExamItem { Name = "腰椎MR平扫", Code = "MR-LSPINE", BodyPart = "腰椎", ModalityId = mr },
                new ExamItem { Name = "腹部超声", Code = "US-ABD", BodyPart = "腹部", ModalityId = us });
            db.SaveChanges();
        }

        if (!db.Patients.Any())
        {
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
            db.SaveChanges();
        }

        if (!db.Exams.Any())
        {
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

            db.Exams.AddRange(
                NewExam("EX20261201001", p1, chestCt, deptNk, ExamPriority.Normal, ExamStatus.Completed,
                    today.AddHours(9.5), "咳嗽两周，排除肺部感染"),
                NewExam("EX20261201002", p2, headCt, deptJzk, ExamPriority.Urgent, ExamStatus.InProgress,
                    today.AddHours(12.5), "外伤后头痛"),
                NewExam("EX20261201003", p3, spineMr, deptGk, ExamPriority.Normal, ExamStatus.Scheduled,
                    today.AddHours(15.5), "腰痛伴下肢放射痛"),
                NewExam("EX20261201004", p2, abdUs, deptWk, ExamPriority.Normal, ExamStatus.Registered,
                    null, "右上腹隐痛"),
                NewExam("EX20261201005", p1, chestDr, deptMz, ExamPriority.Normal, ExamStatus.Reported,
                    today.AddHours(7.5), "常规体检"));
            db.SaveChanges();

            // 给「已报告」的检查补一份待审核报告，方便演示审核流程
            var reported = db.Exams.First(e => e.ExamNo == "EX20261201005");
            db.Reports.Add(new Report
            {
                ExamId = reported.Id,
                Findings = "两肺野清晰，肺纹理走行正常。心膈未见异常。",
                Impression = "胸部正位片未见明显异常。",
                Status = ReportStatus.PendingReview,
                SubmittedAt = DateTime.Now.AddHours(-2)
            });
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
        ExamPriority priority, ExamStatus status, DateTime? scheduled, string clinical)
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
            Status = status,
            ScheduledTime = scheduled,
            ClinicalDiagnosis = clinical,
            RequestDoctor = "门诊医生",
            CreatedAt = DateTime.Now.AddDays(-1)
        };
    }
}
