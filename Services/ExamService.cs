using Microsoft.EntityFrameworkCore;
using RisWebDemo.Data;
using RisWebDemo.Models;

namespace RisWebDemo.Services;

/// <summary>检查申请的业务逻辑与状态流转。状态机与权限判断都在这一层收口，Controller 只做编排。</summary>
public class ExamService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUser _current;
    private readonly AuditService _audit;
    private readonly PacsService _pacs;

    public ExamService(AppDbContext db, ICurrentUser current, AuditService audit, PacsService pacs)
    {
        _db = db;
        _current = current;
        _audit = audit;
        _pacs = pacs;
    }

    // ---------------- 查询 ----------------

    public IQueryable<Exam> Query() =>
        _db.Exams
            .Include(e => e.Patient)
            .Include(e => e.ExamItem)
            .Include(e => e.Modality)
            .Include(e => e.Department);

    public List<Exam> Search(ExamStatus? status, int? modalityId, string? keyword)
    {
        var query = Query();

        if (status is { } s)
            query = query.Where(e => e.Status == s);

        if (modalityId is > 0)
            query = query.Where(e => e.ModalityId == modalityId);

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            query = query.Where(e =>
                e.ExamNo.Contains(k) ||
                e.Patient!.Name.Contains(k) ||
                e.Patient.PatientNo.Contains(k) ||
                e.ExamItem!.Name.Contains(k));
        }

        return query.OrderByDescending(e => e.Id).Take(200).ToList();
    }

    public Exam? Find(int id) => Query().FirstOrDefault(e => e.Id == id);

    /// <summary>已登记但未预约的检查，用于工作台排队展示。</summary>
    public List<Exam> Pending() =>
        Query().Where(e => e.Status == ExamStatus.Registered || e.Status == ExamStatus.Scheduled)
               .OrderBy(e => e.Priority).ThenBy(e => e.ScheduledTime)
               .ToList();

    // ---------------- 业务动作 ----------------

    /// <summary>登记新的检查申请。</summary>
    public Exam Register(int patientId, int examItemId, int? modalityId, int? departmentId,
        string bodyPart, ExamPriority priority, DateTime? scheduledTime, string clinicalDiagnosis, string requestDoctor)
    {
        if (!_current.IsInRole(UserRole.Registrar, UserRole.Admin))
            throw new BusinessException("当前角色没有登记检查的权限。");

        var patient = _db.Patients.FirstOrDefault(p => p.Id == patientId)
            ?? throw new BusinessException("患者不存在。");

        var item = _db.ExamItems.FirstOrDefault(i => i.Id == examItemId)
            ?? throw new BusinessException("检查项目不存在。");

        // 急诊判定：加急/危急优先级，或由急诊科提出申请。急诊报告参与工作量折算并用更短的时限。
        var deptCode = departmentId is { } did
            ? _db.Departments.Where(d => d.Id == did).Select(d => d.Code).FirstOrDefault()
            : null;

        var exam = new Exam
        {
            ExamNo = NextExamNo(),
            PatientId = patient.Id,
            ExamItemId = item.Id,
            ModalityId = modalityId ?? item.ModalityId,
            DepartmentId = departmentId,
            BodyPart = string.IsNullOrWhiteSpace(bodyPart) ? item.BodyPart : bodyPart.Trim(),
            Priority = priority,
            IsEmergency = priority != ExamPriority.Normal || deptCode == "JZK",
            Status = ExamStatus.Registered,
            ScheduledTime = scheduledTime,
            ClinicalDiagnosis = clinicalDiagnosis?.Trim() ?? string.Empty,
            RequestDoctor = requestDoctor?.Trim() ?? string.Empty,
            CreatedAt = DateTime.Now
        };

        _db.Exams.Add(exam);
        _db.SaveChanges();

        _pacs.PushWorklist(exam);
        _db.SaveChanges();

        _audit.Log("登记检查", $"检查号 {exam.ExamNo}，患者 {patient.Name}，项目 {item.Name}");
        return exam;
    }

    /// <summary>预约检查时间：已登记 → 已预约。</summary>
    public void Schedule(int examId, DateTime scheduledTime)
    {
        if (!_current.IsInRole(UserRole.Registrar, UserRole.Admin))
            throw new BusinessException("当前角色没有预约排程的权限。");

        var exam = _db.Exams.FirstOrDefault(e => e.Id == examId)
            ?? throw new BusinessException("检查不存在。");

        if (exam.Status != ExamStatus.Registered)
            throw new BusinessException($"只有「已登记」的检查可以预约，当前状态：{exam.Status.StatusText()}。");

        exam.Status = ExamStatus.Scheduled;
        exam.ScheduledTime = scheduledTime;
        _db.SaveChanges();

        _audit.Log("预约检查", $"检查号 {exam.ExamNo}，预约时间 {scheduledTime:yyyy-MM-dd HH:mm}");
    }

    /// <summary>开始检查：已预约/已登记 → 检查中。</summary>
    public void Start(int examId)
    {
        if (!_current.IsInRole(UserRole.Technician, UserRole.Admin))
            throw new BusinessException("当前角色没有「开始检查」的权限。");

        var exam = _db.Exams.FirstOrDefault(e => e.Id == examId)
            ?? throw new BusinessException("检查不存在。");

        if (exam.Status is not (ExamStatus.Scheduled or ExamStatus.Registered))
            throw new BusinessException($"当前状态（{exam.Status.StatusText()}）不能开始检查。");

        exam.Status = ExamStatus.InProgress;
        exam.StartedAt = DateTime.Now;
        _db.SaveChanges();

        _audit.Log("开始检查", $"检查号 {exam.ExamNo}");
    }

    /// <summary>完成检查：检查中 → 已完成。</summary>
    public void Complete(int examId)
    {
        if (!_current.IsInRole(UserRole.Technician, UserRole.Admin))
            throw new BusinessException("当前角色没有「完成检查」的权限。");

        var exam = _db.Exams.FirstOrDefault(e => e.Id == examId)
            ?? throw new BusinessException("检查不存在。");

        if (exam.Status != ExamStatus.InProgress)
            throw new BusinessException($"只有「检查中」的检查可以完成，当前状态：{exam.Status.StatusText()}。");

        exam.Status = ExamStatus.Completed;
        exam.CompletedAt = DateTime.Now;
        _db.SaveChanges();

        _audit.Log("完成检查", $"检查号 {exam.ExamNo}");
    }

    // ---------------- 主数据 ----------------

    public List<Patient> Patients(string? keyword)
    {
        var query = _db.Patients.AsQueryable();
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            query = query.Where(p => p.Name.Contains(k) || p.PatientNo.Contains(k) || p.MedicalRecordNo.Contains(k));
        }
        return query.OrderByDescending(p => p.Id).Take(100).ToList();
    }

    public Patient? FindPatient(int id) => _db.Patients.FirstOrDefault(p => p.Id == id);

    public List<Modality> Modalities() => _db.Modalities.OrderBy(m => m.Id).ToList();

    public List<Department> Departments() => _db.Departments.OrderBy(d => d.Id).ToList();

    public List<ExamItem> ExamItems() => _db.ExamItems.OrderBy(i => i.Id).ToList();

    /// <summary>生成检查号：EX + yyyyMMdd + 三位序号。</summary>
    private string NextExamNo()
    {
        var prefix = $"EX{DateTime.Now:yyyyMMdd}";
        var todayCount = _db.Exams.Count(e => e.ExamNo.StartsWith(prefix));
        return $"{prefix}{todayCount + 1:D3}";
    }
}
