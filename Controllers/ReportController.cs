using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RisWebDemo.Services;

namespace RisWebDemo.Controllers;

[Authorize(Roles = "Admin,Doctor")]
public class ReportController : BaseController
{
    private readonly ReportService _reports;

    public ReportController(ReportService reports) => _reports = reports;

    public IActionResult Index(int? examId)
    {
        ViewData["ExamId"] = examId;
        if (examId is { } id)
        {
            ViewData["Exam"] = _reports.FindExam(id);
            ViewData["Report"] = _reports.FindByExam(id);
        }
        return View(_reports.WritingList());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult SaveDraft(int examId, string? findings, string? impression)
    {
        Try(() => _reports.SaveDraft(examId, findings ?? string.Empty, impression ?? string.Empty), "草稿已保存。");
        return RedirectToAction(nameof(Index), new { examId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Submit(int examId, string? findings, string? impression)
    {
        Try(() => _reports.Submit(examId, findings ?? string.Empty, impression ?? string.Empty), "报告已提交审核。");
        return RedirectToAction(nameof(Index), new { examId });
    }
}
