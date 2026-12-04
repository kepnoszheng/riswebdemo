using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RisWebDemo.Models;
using RisWebDemo.Services;

namespace RisWebDemo.Controllers;

[Authorize(Roles = "Admin,Registrar")]
public class ExamRegisterController : BaseController
{
    private readonly ExamService _exams;

    public ExamRegisterController(ExamService exams) => _exams = exams;

    public IActionResult Index(string? keyword, int? patientId)
    {
        ViewData["Keyword"] = keyword;
        ViewData["SelectedPatientId"] = patientId;
        ViewData["Modalities"] = _exams.Modalities();
        ViewData["Departments"] = _exams.Departments();
        ViewData["ExamItems"] = _exams.ExamItems();
        return View(_exams.Patients(keyword));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Register(int patientId, int examItemId, int? modalityId, int? departmentId,
        string? bodyPart, ExamPriority priority, DateTime? scheduledTime,
        string? clinicalDiagnosis, string? requestDoctor)
    {
        if (patientId <= 0)
        {
            Fail("请先在左侧选择患者。");
            return RedirectToAction(nameof(Index));
        }

        if (examItemId <= 0)
        {
            Fail("请选择检查项目。");
            return RedirectToAction(nameof(Index), new { patientId });
        }

        Try(() => _exams.Register(patientId, examItemId, modalityId, departmentId,
                bodyPart ?? string.Empty, priority, scheduledTime,
                clinicalDiagnosis ?? string.Empty, requestDoctor ?? string.Empty),
            "检查登记成功。");

        return RedirectToAction(nameof(Index), new { patientId });
    }
}
