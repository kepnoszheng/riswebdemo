using RisWebDemo.Data;
using RisWebDemo.Models;

namespace RisWebDemo.Services;

/// <summary>患者主索引维护。</summary>
public class PatientService
{
    private readonly AppDbContext _db;
    private readonly AuditService _audit;

    public PatientService(AppDbContext db, AuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    public List<Patient> Search(string? keyword)
    {
        var query = _db.Patients.AsQueryable();
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim();
            query = query.Where(p =>
                p.Name.Contains(k) || p.PatientNo.Contains(k) || p.MedicalRecordNo.Contains(k) || p.Phone.Contains(k));
        }
        return query.OrderByDescending(p => p.Id).Take(200).ToList();
    }

    public Patient? Find(int id) => _db.Patients.FirstOrDefault(p => p.Id == id);

    public Patient Create(Patient input)
    {
        if (string.IsNullOrWhiteSpace(input.Name))
            throw new BusinessException("患者姓名不能为空。");

        input.PatientNo = NextPatientNo();
        input.CreatedAt = DateTime.Now;
        _db.Patients.Add(input);
        _db.SaveChanges();

        _audit.Log("新建患者", $"患者号 {input.PatientNo}，姓名 {input.Name}");
        return input;
    }

    public void Update(Patient input)
    {
        var entity = _db.Patients.FirstOrDefault(p => p.Id == input.Id)
            ?? throw new BusinessException("患者不存在。");

        entity.Name = input.Name?.Trim() ?? string.Empty;
        entity.Gender = input.Gender;
        entity.BirthDate = input.BirthDate;
        entity.Phone = input.Phone?.Trim() ?? string.Empty;
        entity.IdCard = input.IdCard?.Trim() ?? string.Empty;
        entity.MedicalRecordNo = input.MedicalRecordNo?.Trim() ?? string.Empty;

        _db.SaveChanges();
        _audit.Log("修改患者", $"患者号 {entity.PatientNo}，姓名 {entity.Name}");
    }

    /// <summary>患者号：P + yyyyMMdd + 三位序号。</summary>
    private string NextPatientNo()
    {
        var prefix = $"P{DateTime.Now:yyyyMMdd}";
        var count = _db.Patients.Count(p => p.PatientNo.StartsWith(prefix));
        return $"{prefix}{count + 1:D3}";
    }
}
