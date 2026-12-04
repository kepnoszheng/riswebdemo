using System.ComponentModel.DataAnnotations;

namespace RisWebDemo.Models;

/// <summary>系统用户。</summary>
public class User
{
    public int Id { get; set; }

    [Required, StringLength(32)]
    public string Username { get; set; } = string.Empty;

    [Required]
    public string PasswordHash { get; set; } = string.Empty;

    [Required, StringLength(32)]
    public string DisplayName { get; set; } = string.Empty;

    public UserRole Role { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>临床科室（申请科室）。</summary>
public class Department
{
    public int Id { get; set; }

    [Required, StringLength(32)]
    public string Name { get; set; } = string.Empty;

    [StringLength(16)]
    public string Code { get; set; } = string.Empty;
}

/// <summary>检查设备（DR / CT / MR / 超声…）。</summary>
public class Modality
{
    public int Id { get; set; }

    [Required, StringLength(32)]
    public string Name { get; set; } = string.Empty;

    [StringLength(16)]
    public string Code { get; set; } = string.Empty;
}

/// <summary>检查项目，例如「胸部 CT 平扫」。</summary>
public class ExamItem
{
    public int Id { get; set; }

    [Required, StringLength(64)]
    public string Name { get; set; } = string.Empty;

    [StringLength(16)]
    public string Code { get; set; } = string.Empty;

    /// <summary>默认检查部位。</summary>
    [StringLength(32)]
    public string BodyPart { get; set; } = string.Empty;

    /// <summary>推荐设备，登记时自动带出。</summary>
    public int? ModalityId { get; set; }
    public Modality? Modality { get; set; }
}

/// <summary>患者主索引。</summary>
public class Patient
{
    public int Id { get; set; }

    /// <summary>患者号，系统自动生成（P + 日期 + 序号）。</summary>
    [Required, StringLength(24)]
    public string PatientNo { get; set; } = string.Empty;

    [Required(ErrorMessage = "请填写患者姓名"), StringLength(32)]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "请选择性别")]
    public string Gender { get; set; } = "男";

    [DataType(DataType.Date)]
    public DateTime BirthDate { get; set; } = new(1990, 1, 1);

    [StringLength(20)]
    public string Phone { get; set; } = string.Empty;

    [StringLength(24)]
    public string IdCard { get; set; } = string.Empty;

    [StringLength(24)]
    public string MedicalRecordNo { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    /// <summary>按出生日期推算年龄，视图直接展示。</summary>
    public int Age
    {
        get
        {
            var today = DateTime.Today;
            var age = today.Year - BirthDate.Year;
            if (BirthDate.Date > today.AddYears(-age)) age--;
            return age < 0 ? 0 : age;
        }
    }
}

/// <summary>检查申请单。RIS 的核心业务对象。</summary>
public class Exam
{
    public int Id { get; set; }

    /// <summary>检查号，即 DICOM Accession Number。</summary>
    [Required, StringLength(24)]
    public string ExamNo { get; set; } = string.Empty;

    public int PatientId { get; set; }
    public Patient? Patient { get; set; }

    public int ExamItemId { get; set; }
    public ExamItem? ExamItem { get; set; }

    public int? ModalityId { get; set; }
    public Modality? Modality { get; set; }

    public int? DepartmentId { get; set; }
    public Department? Department { get; set; }

    [StringLength(32)]
    public string BodyPart { get; set; } = string.Empty;

    public ExamPriority Priority { get; set; } = ExamPriority.Normal;

    public ExamStatus Status { get; set; } = ExamStatus.Registered;

    /// <summary>预约检查时间。</summary>
    public DateTime? ScheduledTime { get; set; }

    /// <summary>临床诊断 / 申请目的。</summary>
    [StringLength(200)]
    public string ClinicalDiagnosis { get; set; } = string.Empty;

    /// <summary>申请医生。</summary>
    [StringLength(32)]
    public string RequestDoctor { get; set; } = string.Empty;

    /// <summary>DICOM Study Instance UID，推送 PACS 时生成。</summary>
    [StringLength(80)]
    public string StudyInstanceUid { get; set; } = string.Empty;

    /// <summary>是否已推送 PACS，用于幂等控制。</summary>
    public bool PacsPushed { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>诊断报告，与检查一对一。</summary>
public class Report
{
    public int Id { get; set; }

    public int ExamId { get; set; }
    public Exam? Exam { get; set; }

    /// <summary>影像所见。</summary>
    [StringLength(2000)]
    public string Findings { get; set; } = string.Empty;

    /// <summary>诊断意见。</summary>
    [StringLength(2000)]
    public string Impression { get; set; } = string.Empty;

    public ReportStatus Status { get; set; } = ReportStatus.Draft;

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? SubmittedAt { get; set; }
    public DateTime? AuditedAt { get; set; }

    /// <summary>审核医生。</summary>
    public int? AuditorId { get; set; }

    /// <summary>退回原因。</summary>
    [StringLength(200)]
    public string RejectReason { get; set; } = string.Empty;
}

/// <summary>审计日志，关键操作留痕。</summary>
public class AuditLog
{
    public int Id { get; set; }

    [StringLength(32)]
    public string UserName { get; set; } = string.Empty;

    [StringLength(32)]
    public string Action { get; set; } = string.Empty;

    [StringLength(400)]
    public string Detail { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
