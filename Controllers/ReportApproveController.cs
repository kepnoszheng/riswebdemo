using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RisWebDemo.Services;

namespace RisWebDemo.Controllers;

[Authorize(Roles = "Admin,Auditor")]
public class ReportApproveController : BaseController
{
    private readonly ReportService _reports;

    public ReportApproveController(ReportService reports) => _reports = reports;

    public IActionResult Index(int? reportId)
    {
        ViewData["ReportId"] = reportId;
        if (reportId is { } id)
            ViewData["Report"] = _reports.Find(id);

        return View(_reports.PendingReviewList());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Approve(int reportId)
    {
        Try(() => _reports.Approve(reportId), "报告审核通过。");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Reject(int reportId, string? reason)
    {
        Try(() => _reports.Reject(reportId, reason ?? string.Empty), "报告已退回修改。");
        return RedirectToAction(nameof(Index));
    }
}
