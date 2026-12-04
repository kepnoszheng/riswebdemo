using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RisWebDemo.Models;
using RisWebDemo.Services;

namespace RisWebDemo.Controllers;

[Authorize]
public class WorklistController : BaseController
{
    private readonly ExamService _exams;

    public WorklistController(ExamService exams) => _exams = exams;

    public IActionResult Index(ExamStatus? status, int? modalityId, string? keyword)
    {
        ViewData["Status"] = status;
        ViewData["ModalityId"] = modalityId;
        ViewData["Keyword"] = keyword;
        ViewData["Modalities"] = _exams.Modalities();
        // 供顶部「预约排程」操作条使用：只列已登记待预约的检查
        ViewData["Registered"] = _exams.Search(ExamStatus.Registered, null, null);
        return View(_exams.Search(status, modalityId, keyword));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Schedule(int examId, DateTime? scheduledTime)
    {
        if (scheduledTime is null)
        {
            Fail("请选择预约时间。");
            return RedirectToAction(nameof(Index));
        }

        Try(() => _exams.Schedule(examId, scheduledTime.Value), "预约成功。");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Start(int examId)
    {
        Try(() => _exams.Start(examId), "已开始检查。");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Complete(int examId)
    {
        Try(() => _exams.Complete(examId), "检查已完成。");
        return RedirectToAction(nameof(Index));
    }
}
