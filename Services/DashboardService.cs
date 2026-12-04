using Microsoft.EntityFrameworkCore;
using RisWebDemo.Data;
using RisWebDemo.Models;

namespace RisWebDemo.Services;

public class DashboardStats
{
    public int PatientCount { get; set; }
    public int TodayExamCount { get; set; }
    public int PendingReviewCount { get; set; }
    public int TodayCompletedCount { get; set; }
    public List<Exam> RecentExams { get; set; } = new();
}

/// <summary>工作台统计。只做只读聚合，不涉及业务规则。</summary>
public class DashboardService
{
    private readonly AppDbContext _db;

    public DashboardService(AppDbContext db) => _db = db;

    public DashboardStats Load()
    {
        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);

        return new DashboardStats
        {
            PatientCount = _db.Patients.Count(),
            TodayExamCount = _db.Exams.Count(e => e.CreatedAt >= today && e.CreatedAt < tomorrow),
            PendingReviewCount = _db.Reports.Count(r => r.Status == ReportStatus.PendingReview),
            TodayCompletedCount = _db.Exams.Count(e =>
                e.Status >= ExamStatus.Completed && e.ScheduledTime >= today && e.ScheduledTime < tomorrow),
            RecentExams = _db.Exams
                .Include(e => e.Patient)
                .Include(e => e.ExamItem)
                .Include(e => e.Modality)
                .OrderByDescending(e => e.Id)
                .Take(10)
                .ToList()
        };
    }
}
