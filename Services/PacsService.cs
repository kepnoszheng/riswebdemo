using RisWebDemo.Models;

namespace RisWebDemo.Services;

/// <summary>
/// PACS 对接模拟。真实环境对应 DICOM Modality Worklist（MPPS），
/// 这里只生成 Study Instance UID 并标记幂等，不做图像传输。
/// </summary>
public class PacsService
{
    private readonly ILogger<PacsService> _logger;

    public PacsService(ILogger<PacsService> logger) => _logger = logger;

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

    /// <summary>生成 DICOM Study Instance UID（演示用，2.25 前缀 + 随机数字）。</summary>
    private static string GenerateStudyInstanceUid()
    {
        var guid = Guid.NewGuid().ToString("N");
        var digits = string.Concat(guid.Select(c => (char)('0' + (c % 10))));
        return $"1.2.826.0.1.3680043.10.999.{digits}";
    }
}
