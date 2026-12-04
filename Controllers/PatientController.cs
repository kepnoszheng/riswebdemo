using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RisWebDemo.Models;
using RisWebDemo.Services;

namespace RisWebDemo.Controllers;

[Authorize(Roles = "Admin,Registrar")]
public class PatientController : BaseController
{
    private readonly PatientService _patients;

    public PatientController(PatientService patients) => _patients = patients;

    public IActionResult Index(string? keyword, int? editId)
    {
        ViewData["Keyword"] = keyword;
        ViewData["EditPatient"] = editId is { } id ? _patients.Find(id) : null;
        return View(_patients.Search(keyword));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Create(Patient input)
    {
        if (!ModelState.IsValid)
        {
            Fail("请检查必填项：姓名、性别。");
            return RedirectToAction(nameof(Index));
        }

        Try(() => _patients.Create(input), $"患者「{input.Name}」建档成功。");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Update(Patient input)
    {
        Try(() => _patients.Update(input), $"患者「{input.Name}」信息已更新。");
        return RedirectToAction(nameof(Index));
    }
}
