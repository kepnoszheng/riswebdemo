using Microsoft.EntityFrameworkCore;
using RisWebDemo.Data;
using RisWebDemo.Models;

namespace RisWebDemo.Services;

/// <summary>报告书写与审核。报告状态与检查状态必须联动，联动规则集中在这里。</summary>
public class ReportService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUser _current;
    private readonly AuditService _audit;

    public ReportService(AppDbContext db, ICurrentUser current, AuditService audit)
    {
        _db = db;
        _current = current;
        _audit = audit;
    }

    /// <summary>待书写列表：检查已完成、或报告被退回。</summary>
    public List<Exam> WritingList()
    {
        return _db.Exams
            .Include(e => e.Patient).Include(e => e.ExamItem).Include(e => e.Modality)
            .Include(e => e.Department)
            .Where(e => e.Status == ExamStatus.Completed || e.Status == ExamStatus.Reported)
            .OrderByDescending(e => e.Id)
            .Take(100)
            .ToList();
    }

    /// <summary>待审核列表：报告状态为待审核。</summary>
    public List<Report> PendingReviewList()
    {
        return _db.Reports
            .Include(r => r.Exam).ThenInclude(e => e!.Patient)
            .Include(r => r.Exam).ThenInclude(e => e!.ExamItem)
            .Where(r => r.Status == ReportStatus.PendingReview)
            .OrderBy(r => r.SubmittedAt)
            .ToList();
    }

    public Exam? FindExam(int examId) =>
        _db.Exams.Include(e => e.Patient).Include(e => e.ExamItem)
            .Include(e => e.Modality).Include(e => e.Department)
            .FirstOrDefault(e => e.Id == examId);

    public Report? FindByExam(int examId) =>
        _db.Reports.Include(r => r.Exam).ThenInclude(e => e!.Patient)
            .Include(r => r.Exam).ThenInclude(e => e!.ExamItem)
            .FirstOrDefault(r => r.ExamId == examId);

    public Report? Find(int reportId) =>
        _db.Reports.Include(r => r.Exam).ThenInclude(e => e!.Patient)
            .Include(r => r.Exam).ThenInclude(e => e!.ExamItem)
            .FirstOrDefault(r => r.Id == reportId);

    /// <summary>保存草稿。允许反复保存，覆盖原有内容。</summary>
    public void SaveDraft(int examId, string findings, string impression, bool isPositive = false)
    {
        EnsureCanWrite();

        var exam = _db.Exams.FirstOrDefault(e => e.Id == examId)
            ?? throw new BusinessException("检查不存在。");

        if (exam.Status is ExamStatus.Registered or ExamStatus.Scheduled or ExamStatus.InProgress)
            throw new BusinessException("检查尚未完成，不能书写报告。");

        var report = _db.Reports.FirstOrDefault(r => r.ExamId == examId);
        if (report is null)
        {
            report = new Report { ExamId = examId, CreatedAt = DateTime.Now, AuthorId = _current.Id };
            _db.Reports.Add(report);
        }
        else if (report.Status == ReportStatus.PendingReview)
        {
            throw new BusinessException("报告已提交审核，不能再修改。如需修改请联系审核医生退回。");
        }
        else if (report.Status == ReportStatus.Approved)
        {
            throw new BusinessException("报告已审核通过，不能再修改。");
        }

        report.Findings = findings?.Trim() ?? string.Empty;
        report.Impression = impression?.Trim() ?? string.Empty;
        report.Status = ReportStatus.Draft;
        report.IsPositive = isPositive;
        report.AuthorId ??= _current.Id;

        _db.SaveChanges();
        _audit.Log("保存报告草稿", $"检查号 {exam.ExamNo}");
    }

    /// <summary>提交审核：草稿/已退回 → 待审核，同时检查状态置为「已报告」。</summary>
    public void Submit(int examId, string findings, string impression, bool isPositive = false)
    {
        EnsureCanWrite();

        var exam = _db.Exams.FirstOrDefault(e => e.Id == examId)
            ?? throw new BusinessException("检查不存在。");

        if (string.IsNullOrWhiteSpace(impression))
            throw new BusinessException("诊断意见不能为空，无法提交审核。");

        var report = _db.Reports.FirstOrDefault(r => r.ExamId == examId)
            ?? throw new BusinessException("请先保存草稿再提交。");

        if (report.Status == ReportStatus.PendingReview)
            throw new BusinessException("报告已在审核中，请勿重复提交。");
        if (report.Status == ReportStatus.Approved)
            throw new BusinessException("报告已审核通过，不能再提交。");

        // 退回后重写计一次修改，属质控负向项
        if (report.Status == ReportStatus.Rejected)
            report.ModifyCount++;

        report.Findings = findings?.Trim() ?? string.Empty;
        report.Impression = impression.Trim();
        report.Status = ReportStatus.PendingReview;
        report.SubmittedAt = DateTime.Now;
        report.RejectReason = string.Empty;
        report.IsPositive = isPositive;
        report.AuthorId ??= _current.Id;

        exam.Status = ExamStatus.Reported;

        _db.SaveChanges();
        _audit.Log("提交报告审核", $"检查号 {exam.ExamNo}");
    }

    /// <summary>撤回报告：待审核 → 草稿，由书写医生本人操作，撤回次数计入质控。</summary>
    public void Withdraw(int examId)
    {
        EnsureCanWrite();

        var report = _db.Reports.FirstOrDefault(r => r.ExamId == examId)
            ?? throw new BusinessException("报告不存在。");

        if (report.Status != ReportStatus.PendingReview)
            throw new BusinessException("只有「待审核」的报告可以撤回。");

        report.Status = ReportStatus.Draft;
        report.WithdrawCount++;
        report.SubmittedAt = null;

        var exam = _db.Exams.FirstOrDefault(e => e.Id == examId);
        if (exam is not null && exam.Status == ExamStatus.Reported)
            exam.Status = ExamStatus.Completed;

        _db.SaveChanges();
        _audit.Log("撤回报告", $"检查号 {exam?.ExamNo}");
    }

    /// <summary>审核通过：待审核 → 已审核，检查状态置为「已审核」。</summary>
    public void Approve(int reportId)
    {
        EnsureCanAudit();

        var report = _db.Reports.Include(r => r.Exam).FirstOrDefault(r => r.Id == reportId)
            ?? throw new BusinessException("报告不存在。");

        if (report.Status != ReportStatus.PendingReview)
            throw new BusinessException("只有「待审核」的报告可以审核。");

        report.Status = ReportStatus.Approved;
        report.AuditedAt = DateTime.Now;
        report.AuditorId = _current.Id;

        if (report.Exam is not null)
            report.Exam.Status = ExamStatus.Audited;

        _db.SaveChanges();
        _audit.Log("审核通过", $"检查号 {report.Exam?.ExamNo}");
    }

    /// <summary>退回修改：待审核 → 已退回，检查状态退回「已完成」，医生可重写。</summary>
    public void Reject(int reportId, string reason)
    {
        EnsureCanAudit();

        if (string.IsNullOrWhiteSpace(reason))
            throw new BusinessException("退回必须填写退回原因。");

        var report = _db.Reports.Include(r => r.Exam).FirstOrDefault(r => r.Id == reportId)
            ?? throw new BusinessException("报告不存在。");

        if (report.Status != ReportStatus.PendingReview)
            throw new BusinessException("只有「待审核」的报告可以退回。");

        report.Status = ReportStatus.Rejected;
        report.RejectReason = reason.Trim();
        report.AuditedAt = DateTime.Now;
        report.AuditorId = _current.Id;

        if (report.Exam is not null)
            report.Exam.Status = ExamStatus.Completed;

        _db.SaveChanges();
        _audit.Log("退回报告", $"检查号 {report.Exam?.ExamNo}，原因：{reason}");
    }

    private void EnsureCanWrite()
    {
        if (!_current.IsInRole(UserRole.Doctor, UserRole.Admin))
            throw new BusinessException("当前角色没有书写报告的权限。");
    }

    private void EnsureCanAudit()
    {
        if (!_current.IsInRole(UserRole.Auditor, UserRole.Admin))
            throw new BusinessException("当前角色没有审核报告的权限。");
    }
}
