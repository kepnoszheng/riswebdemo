using Microsoft.Extensions.Options;
using RisWebDemo.Models;

namespace RisWebDemo.Services;

/// <summary>
/// PACS 对接。
///
/// 两个方向：
/// 1) 登记时下发 Worklist（C-STORE / MWL），生成 Study Instance UID；
/// 2) 医生阅片时按 StudyInstanceUID 调用阅片器（URL 调阅或 C-MOVE 推送）。
///
/// 本 Demo 只打通第 1 步的 UID 生成与第 2 步的地址拼装，不传真实 DICOM 数据。
/// 真实 MOVE 逻辑见 <see cref="QueryRetrieveAsync"/> 的注释骨架。
/// </summary>
public class PacsService
{
    private readonly ILogger<PacsService> _logger;

    public PacsService(ILogger<PacsService> logger, IOptions<PacsOptions> options)
    {
        _logger = logger;
        Options = options.Value;
    }

    public PacsOptions Options { get; }

    /// <summary>推送检查申请到 PACS。同一检查只推送一次，避免重复建模。</summary>
    public void PushWorklist(Exam exam)
    {
        if (exam.PacsPushed && !string.IsNullOrEmpty(exam.StudyInstanceUid))
        {
            _logger.LogInformation("检查 {ExamNo} 已推送 PACS，跳过", exam.ExamNo);
            return;
        }

        exam.StudyInstanceUid = GenerateStudyInstanceUid();
        exam.PacsPushed = true;
        _logger.LogInformation("推送 PACS Worklist: AccessionNumber={ExamNo}, StudyInstanceUID={Uid}",
            exam.ExamNo, exam.StudyInstanceUid);
    }

    /// <summary>
    /// 生成医生阅片要用的地址。
    /// Mock 模式走站内模拟阅片页；WebViewer 模式按模板拼真实 PACS 地址。
    /// </summary>
    public string BuildViewerUrl(Exam exam)
    {
        if (Options.IsMock || string.IsNullOrWhiteSpace(Options.ViewerUrlTemplate))
            return $"/Viewer/Index?examId={exam.Id}";

        return Options.ViewerUrlTemplate
            .Replace("{studyUid}", Uri.EscapeDataString(exam.StudyInstanceUid ?? string.Empty))
            .Replace("{accessionNo}", Uri.EscapeDataString(exam.ExamNo))
            .Replace("{patientId}", Uri.EscapeDataString(exam.PatientId.ToString()))
            .Replace("{patientNo}", Uri.EscapeDataString(exam.Patient?.PatientNo ?? string.Empty))
            .Replace("{patientName}", Uri.EscapeDataString(exam.Patient?.Name ?? string.Empty))
            .Replace("{modality}", Uri.EscapeDataString(exam.Modality?.Code ?? string.Empty));
    }

    /// <summary>
    /// 真实环境下的 C-FIND + C-MOVE 骨架（需要 fo-dicom 包，本 Demo 不引入）。
    ///
    /// 流程：
    ///   1. C-FIND 用 AccessionNumber 查回 StudyInstanceUID（若 RIS 已存 UID 可跳过这步）；
    ///   2. C-MOVE 指定 Destination AE，让 PACS 把影像推到阅片工作站；
    ///   3. 工作站收到图后刷新序列列表。
    ///
    /// 实施要点：
    ///   - 目标 AE Title 必须在 PACS 侧登记，且工作站 104 端口对 PACS 可达；
    ///   - 刚扫完的检查可能"Study 存在但没有序列"，要区分 UID 错误与归档延迟；
    ///   - 急诊检查建议登记即触发预取（prefetch），否则 30 分钟出报告做不到。
    /// </summary>
    public Task QueryRetrieveAsync(Exam exam, CancellationToken token = default)
    {
        _logger.LogInformation(
            "C-MOVE 请求（未实现，骨架）：SCU={Scu} SCP={Host}:{Port} Destination={Dest} StudyUID={Uid}",
            Options.AeTitle, Options.Host, Options.Port, Options.DestinationAe, exam.StudyInstanceUid);

        return Task.CompletedTask;
    }

    /// <summary>生成 DICOM Study Instance UID（演示用，2.25 前缀 + 随机数字）。</summary>
    private static string GenerateStudyInstanceUid()
    {
        var guid = Guid.NewGuid().ToString("N");
        var digits = string.Concat(guid.Select(c => (char)('0' + (c % 10))));
        return $"1.2.826.0.1.3680043.10.999.{digits}";
    }
}
