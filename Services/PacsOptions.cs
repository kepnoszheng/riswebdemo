namespace RisWebDemo.Services;

/// <summary>
/// PACS 对接参数。真实项目实施时改 appsettings.json 即可，不用动代码。
/// </summary>
public class PacsOptions
{
    public const string Section = "Pacs";

    /// <summary>
    /// 调阅模式：
    /// Mock —— 跳转到系统内置的模拟阅片页，不依赖任何 PACS，断网也能演示；
    /// WebViewer —— 按 ViewerUrlTemplate 拼真实 PACS 的 Web 阅片器地址。
    /// </summary>
    public string Mode { get; set; } = "Mock";

    /// <summary>
    /// Web 阅片器地址模板。占位符：{studyUid} {accessionNo} {patientId} {patientNo} {patientName} {modality}
    /// 每家厂商的参数名不同，实施时要照接口文档逐字对齐。
    /// </summary>
    public string ViewerUrlTemplate { get; set; } =
        "http://pacs.hospital.local/viewer/index.html?studyUID={studyUid}&patientId={patientId}&accessionNo={accessionNo}";

    /// <summary>RIS 自己的 AE Title，PACS 侧要加白名单。</summary>
    public string AeTitle { get; set; } = "RIS_SCU";

    /// <summary>PACS 服务地址与端口（C-FIND / C-MOVE 用）。</summary>
    public string Host { get; set; } = "10.0.0.21";

    public int Port { get; set; } = 104;

    /// <summary>图像接收方 AE Title，通常是阅片工作站或 PACS 的调阅网关。</summary>
    public string DestinationAe { get; set; } = "VIEWER_WS";

    /// <summary>是否 Mock 模式。</summary>
    public bool IsMock => string.Equals(Mode, "Mock", StringComparison.OrdinalIgnoreCase);
}
