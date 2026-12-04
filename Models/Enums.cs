namespace RisWebDemo.Models;

/// <summary>系统角色。</summary>
public enum UserRole
{
    /// <summary>管理员：全部功能。</summary>
    Admin = 0,

    /// <summary>登记员：患者建档、检查登记、预约排程。</summary>
    Registrar = 1,

    /// <summary>技师：开始检查、完成检查。</summary>
    Technician = 2,

    /// <summary>诊断医生：书写与提交报告。</summary>
    Doctor = 3,

    /// <summary>审核医生：审核通过或退回报告。</summary>
    Auditor = 4
}

/// <summary>检查状态，按业务流程单向流转。</summary>
public enum ExamStatus
{
    /// <summary>已登记。</summary>
    Registered = 0,

    /// <summary>已预约。</summary>
    Scheduled = 1,

    /// <summary>检查中。</summary>
    InProgress = 2,

    /// <summary>已完成。</summary>
    Completed = 3,

    /// <summary>已报告。</summary>
    Reported = 4,

    /// <summary>已审核。</summary>
    Audited = 5
}

/// <summary>报告状态。</summary>
public enum ReportStatus
{
    Draft = 0,
    PendingReview = 1,
    Approved = 2,
    Rejected = 3
}

/// <summary>检查优先级。</summary>
public enum ExamPriority
{
    Normal = 0,
    Urgent = 1,
    Critical = 2
}

/// <summary>报告类型。</summary>
public enum ReportKind
{
    /// <summary>普通报告。</summary>
    Normal = 0,

    /// <summary>补充报告（原报告之外新增内容）。</summary>
    Supplementary = 1,

    /// <summary>延迟报告（超出时限后补出）。</summary>
    Delayed = 2
}

/// <summary>枚举的中文显示与样式映射，集中一处，避免散落在视图里。</summary>
public static class EnumDisplay
{
    public static string RoleText(this UserRole role) => role switch
    {
        UserRole.Admin => "管理员",
        UserRole.Registrar => "登记员",
        UserRole.Technician => "技师",
        UserRole.Doctor => "诊断医生",
        UserRole.Auditor => "审核医生",
        _ => role.ToString()
    };

    public static string StatusText(this ExamStatus status) => status switch
    {
        ExamStatus.Registered => "已登记",
        ExamStatus.Scheduled => "已预约",
        ExamStatus.InProgress => "检查中",
        ExamStatus.Completed => "已完成",
        ExamStatus.Reported => "已报告",
        ExamStatus.Audited => "已审核",
        _ => status.ToString()
    };

    public static string ReportStatusText(this ReportStatus status) => status switch
    {
        ReportStatus.Draft => "草稿",
        ReportStatus.PendingReview => "待审核",
        ReportStatus.Approved => "已审核",
        ReportStatus.Rejected => "已退回",
        _ => status.ToString()
    };

    public static string PriorityText(this ExamPriority priority) => priority switch
    {
        ExamPriority.Normal => "普通",
        ExamPriority.Urgent => "加急",
        ExamPriority.Critical => "危急",
        _ => priority.ToString()
    };

    /// <summary>状态对应的 CSS 类，供视图直接使用。</summary>
    public static string StatusCss(this ExamStatus status) => status switch
    {
        ExamStatus.Registered => "tag-gray",
        ExamStatus.Scheduled => "tag-blue",
        ExamStatus.InProgress => "tag-amber",
        ExamStatus.Completed => "tag-green",
        ExamStatus.Reported => "tag-indigo",
        ExamStatus.Audited => "tag-green",
        _ => "tag-gray"
    };

    public static string ReportStatusCss(this ReportStatus status) => status switch
    {
        ReportStatus.Draft => "tag-amber",
        ReportStatus.PendingReview => "tag-indigo",
        ReportStatus.Approved => "tag-green",
        ReportStatus.Rejected => "tag-red",
        _ => "tag-gray"
    };

    public static string PriorityCss(this ExamPriority priority) => priority switch
    {
        ExamPriority.Normal => "tag-gray",
        ExamPriority.Urgent => "tag-amber",
        ExamPriority.Critical => "tag-red",
        _ => "tag-gray"
    };

    public static string KindText(this ReportKind kind) => kind switch
    {
        ReportKind.Normal => "普通",
        ReportKind.Supplementary => "补充",
        ReportKind.Delayed => "延迟",
        _ => kind.ToString()
    };

    public static string KindCss(this ReportKind kind) => kind switch
    {
        ReportKind.Normal => "tag-gray",
        ReportKind.Supplementary => "tag-blue",
        ReportKind.Delayed => "tag-amber",
        _ => "tag-gray"
    };
}
