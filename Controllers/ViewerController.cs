using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RisWebDemo.Services;

namespace RisWebDemo.Controllers;

/// <summary>
/// 影像调阅。真实环境下这里会跳转 PACS 的 Web 阅片器（或触发 C-MOVE），
/// Demo 用一个站内页面承接，保证断网也能把"医生点调阅"这一步演示完整。
///
/// 注意：调阅属于对患者隐私数据的访问，医院等级评审和《网络安全法》都要求留痕，
/// 所以每次打开都会写一条审计日志。
/// </summary>
[Authorize(Roles = "Admin,Doctor,Auditor")]
public class ViewerController : Controller
{
    private readonly ExamService _exams;
    private readonly PacsService _pacs;
    private readonly AuditService _audit;
    private readonly ICurrentUser _current;

    public ViewerController(ExamService exams, PacsService pacs, AuditService audit, ICurrentUser current)
    {
        _exams = exams;
        _pacs = pacs;
        _audit = audit;
        _current = current;
    }

    public IActionResult Index(int examId)
    {
        var exam = _exams.Find(examId);
        if (exam is null) return NotFound();

        _audit.Log("调阅影像",
            $"检查号 {exam.ExamNo}，患者 {exam.Patient?.Name}，StudyInstanceUID {exam.StudyInstanceUid}");

        ViewData["AccessedAt"] = DateTime.Now;
        ViewData["Operator"] = _current.DisplayName;
        ViewData["Pacs"] = _pacs.Options;
        return View(exam);
    }
}
