# RIS 放射信息系统（Web 版）

> ⚠️ **本项目为个人学习演示 Demo，不是医院生产系统，不可用于真实临床诊断。**
> 系统模拟放射科 RIS 的业务流程与后台逻辑，未接入真实 DICOM 设备，不做影像解码与存储。

## 项目背景

本人长期从事医院 PACS / RIS 的实施维保工作，熟悉放射科检查申请、分诊排程、报告书写与审核的真实业务流程。桌面版（WPF）之外，另外实现了这套 Web 版本，用于验证同一套业务模型在 B/S 架构下的落地方式，并系统练习 ASP.NET Core。

- 原型骨架与重复 CRUD 代码使用 AI 辅助生成；
- **业务流程、状态流转规则、数据库字段、分层结构、权限与校验逻辑均按放射科真实需求梳理与实现**。

## 技术栈

| 项 | 选型 |
|---|---|
| 语言 / 运行时 | C# / .NET 8 |
| Web 框架 | ASP.NET Core 8 MVC（Razor 视图，服务端渲染） |
| 数据访问 | EF Core 8 |
| 数据库 | SQLite（切换 Oracle 只需替换 Provider 与连接串） |
| 认证 | Cookie 认证 + Claims（角色） |
| 前端 | 手写 CSS + 少量原生 JS，**不引入 Bootstrap / jQuery 等第三方库** |
| 架构 | `Models` → `Data` → `Services` → `Controllers` / `Views` 四层 |

## 业务流程

```mermaid
flowchart LR
    A[患者登记] --> B[预约排程]
    B --> C[技师开始检查]
    C --> D[检查完成]
    D --> E[医生书写报告]
    E --> F{审核}
    F -->|通过| G[报告生效]
    F -->|退回| E
```

- **检查状态**：`已登记 → 已预约 → 检查中 → 已完成 → 已报告 → 已审核`
- **报告状态**：`草稿 → 待审核 → 已审核 / 已退回`
- 状态流转与角色权限在 `Services` 层收口，Controller 只做编排；不满足前置条件时抛出 `BusinessException`，由基类统一转成页面提示。

## 功能模块

| 模块 | 说明 |
|---|---|
| 登录与权限 | 5 种角色，PBKDF2-SHA256 密码哈希，Cookie 认证，菜单按角色渲染 |
| 工作台 | 患者总数、今日登记、待审核、今日完成 + 最近检查 |
| 患者管理 | 建档、检索、编辑，患者号自动生成 |
| 检查登记 | 选患者 → 选项目/设备/科室 → 生成检查号并模拟推送 PACS |
| 检查工作台 | 预约排程、开始检查、完成检查 |
| 报告编写 | 影像所见 + 诊断意见，保存草稿 / 提交审核，提交后锁定不可改 |
| 报告审核 | 审核通过 / 退回（退回必填原因） |
| 用户管理 | 新增用户、重置密码、启用/停用 |
| 审计日志 | 关键操作留痕，记录操作人、动作、明细与时间 |
| 工作量报表 | 按医生统计报告书写量与审核量，口径与模板可在网页上配置 |
| 报表中心 | 实施在网页上勾选维度和指标即可定义统计报表，医生自助查询并导出，改口径不用改代码 |
| 影像调阅 | 报告与审核页面一键调阅 PACS 影像，带调阅审计 |

### 角色与权限

| 角色 | 代码值 | 可访问功能 |
|---|---|---|
| 管理员 | `Admin` | 全部 |
| 登记员 | `Registrar` | 患者管理、检查登记、检查工作台（预约）、报表中心（查看） |
| 技师 | `Technician` | 检查工作台（开始/完成）、报表中心（查看） |
| 诊断医生 | `Doctor` | 检查工作台、报告编写、报表中心（查看 + 自助查询） |
| 审核医生 | `Auditor` | 检查工作台、报告审核、报表中心（查看 + 自助查询） |

权限有两道：Controller 上的 `[Authorize(Roles=...)]` 控制入口，Service 层守卫控制动作，界面隐藏只是体验优化，不承担安全职责。

## 工作量报表

放射科排班、绩效核算需要能说清楚"谁干了多少、质量如何"。报表按医生出两类结果，**书写量与审核量分别统计、分别计分，不做合并求和**。

### 统计的指标

| 指标 | 说明 |
|---|---|
| 报告书写量 | 区间内已发布报告，按书写医生归集 |
| 报告审核量 | 区间内已审核报告，按审核医生归集 |
| 检查分类数 | DR / CT / MR / 超声 / 胃肠 / 核医学 分项计数 |
| 急诊报告数 | 带急诊标记的报告，按系数折算（默认 1.5 倍，可调） |
| 报告时效 | 平均出报告时长、超时报告数、急诊超时数 |
| 阳性率 | 阳性报告数 ÷ 总报告数，辅助判断工作难度 |
| 修改与重发 | 报告修改次数、撤回重发次数，质控负向扣分项 |
| 会诊与疑难 | 参与会诊例数、双签报告数 |
| 加做与补写 | 补充报告、延迟报告数量 |

### 加权口径

```
书写加权分 = Σ [ 分类权重 × 急诊系数(急诊时) + 会诊加分 + 双签加分
                 − 修改次数×扣分 − 撤回次数×扣分 − 超时扣分 ]
审核加权分 = Σ [ 审核基准权重 × 急诊系数(急诊时) ]
```

审核分不承担书写侧的修改、撤回扣分——审核医生不该为别人的退改背扣分。两张表各有合计，页面明确标注不可相加。

### 口径可配置

指标参数全部存在 `WorkloadConfigs` 表，由实施工程师在 `/Workload/Config` 页面维护，改完立即生效，不写死在代码里：

- **分类权重**：DR 1.0 / CT 1.2 / MR 1.5 / 超声 0.8 / 胃肠 1.1 / 核医学 1.3
- **折算系数**：急诊 1.5 倍（可按院区调至 2.0）、审核基准权重
- **正向加分**：会诊 0.5、双签 0.3
- **负向扣分**：修改 0.2/次、撤回 0.5/次、超时 0.1/份
- **时效阈值**：普通 240 分钟、急诊 60 分钟（常见配 30 或 60）
- **显示开关**：阳性率、时效、分类构成三个区块按需裁剪

一套调好的口径可以存成模板（`WorkloadTemplates`，JSON 快照），换院区、换季度直接套用；报表顶部显示的口径名是与当前参数逐项比对后匹配出来的，参数改过就显示"自定义口径"，不会挂错名。

### 支持导出

`/Workload/Export` 导出 CSV（带 UTF-8 BOM，Excel 直接打开不乱码），书写表、审核表、全院指标三段分开。

## 报表中心（动态报表）

工作量报表回答的是「已知的那几个指标怎么算」；报表中心回答的是「下一个人想统计什么」。后者不靠研发改代码，实施在网页上就能定义一张新报表。

### 两种定义方式

同一张报表表（`ReportDefinitions`）支持两条路，创建时自选：

| | 勾选式（Structured） | SQL 模式（Sql） |
|---|---|---|
| 谁用 | 不会 SQL 的实施、医生自助查询 | 会写 SQL 的实施 |
| 定义存什么 | 维度 + 指标 + 筛选的 JSON | 一段 SQL 文本 + 参数定义 |
| SQL 谁写 | 服务端按元数据拼 | 实施自己写 |
| 能统计什么 | 元数据里有的字段 | 有 SELECT 权限就能统计任何东西 |
| 风险 | 几乎为零 | 需语句校验 + 只读连接兜底 |

两条路都不需要研发改代码、不需要发布重启，保存即生效。**先从勾选式起步，遇到元数据覆盖不到的口径再用 SQL 模式**，这是给实施最省事的顺序。

### 勾选式：靠字段元数据

润乾那类工具的核心是「实施会写 SQL」。勾选式把这一层换成**字段元数据 + 可视化勾选**：

### 三层结构

| 层 | 存哪 | 谁维护 | 改它意味着 |
|---|---|---|---|
| 可统计字段 | `ReportFields` 表 | 研发 | 多一个可勾选的中文维度/指标 |
| 报表定义 | `ReportDefinitions` 表 | 实施 | 多一张报表、改一次口径 |
| 查询结果 | 不落库 | — | — |

字段元数据长这样，`Column` 是 SQL 表达式，前端永远拿不到，只能传 `Key`：

```csharp
new() { Key = "d.author", Column = "ua.DisplayName", Label = "报告医生",
        Type = ReportFieldType.Text, CanGroup = true, CanFilter = true }
new() { Key = "m.positive", Column = "r.IsPositive", Label = "阳性数",
        Type = ReportFieldType.Number, Aggregate = "Sum" }
new() { Key = "m.turnaround",
        Column = "(julianday(r.AuditedAt) - julianday(e.CompletedAt)) * 24 * 60",
        Label = "出报告时长(分)", Aggregate = "Avg" }
```

目前开放 10 个维度（报告日期、报告医生、审核医生、设备类型、申请科室、检查项目、检查部位、患者性别、是否急诊、是否阳性）和 8 个指标（报告数、阳性数、急诊数、会诊数、双签数、修改次数、撤回次数、平均出报告时长）。数据集只有一个 `ExamReport`，即检查 + 报告 + 患者 + 医生的宽表连接。

### 实施的操作路径

1. 进「报表中心 → 新建报表」；
2. 左边勾维度（按什么分组）、勾指标（要算什么数）、勾筛选（日期区间等）；
3. 右边实时出表格，勾一下刷新一次，不用点按钮试错；
4. 填名称、编码、分类，勾「发布到医生端」，保存。

保存后这张报表就出现在所有人的报表目录里，医生点「查看」、选日期、导出 CSV。全程没有 SQL、没有发布、没有重启。

### 生成的 SQL 长什么样

勾选「报告医生 + 设备类型」「报告数 + 阳性数」「报告日期区间」，服务端生成：

```sql
SELECT ua.DisplayName AS "报告医生", m.Code AS "设备类型",
       COUNT(*) AS "报告数", SUM(r.IsPositive) AS "阳性数"
FROM Reports r
JOIN Exams e ON e.Id = r.ExamId
JOIN Patients p ON p.Id = e.PatientId
LEFT JOIN Modalities m ON m.Id = e.ModalityId
...
WHERE date(r.AuditedAt) >= @p0 AND date(r.AuditedAt) < @p1
GROUP BY ua.DisplayName, m.Code
ORDER BY "报告数" DESC
LIMIT 5000
```

页面底部「生成的 SQL」可以展开看，排查口径争议时有用；值和日期全部走参数绑定。

### SQL 模式：实施自己写语句

`/ReportCenter/Sql` 是一个 SQL 编辑器：左边写语句，右边参数面板，下面试运行结果。

```sql
-- 医生工作量：报告数 / 阳性数 / 平均出报告时长
SELECT ua.DisplayName AS 报告医生,
       COUNT(*)       AS 报告数,
       SUM(r.IsPositive) AS 阳性数,
       ROUND(AVG((julianday(r.AuditedAt) - julianday(e.CompletedAt)) * 1440), 1) AS 平均出报告时长_分
FROM Reports r
JOIN Exams e       ON e.Id  = r.ExamId
LEFT JOIN Users ua ON ua.Id = r.AuthorId
WHERE r.Status = 2
  AND date(r.AuditedAt) BETWEEN @from AND @to
GROUP BY ua.DisplayName
ORDER BY 报告数 DESC
```

三个体验点：

1. **参数自动识别**：SQL 里写 `@from`、`@to`，页面立刻解析出来并生成参数行，不用手填参数表；默认值支持 `today`、`-30`、`2026-01-01` 三种写法。
2. **中文别名直出表头**：`AS 报告医生`，页面表头和导出 CSV 都是中文，不需要额外配字段映射。
3. **试运行不落库**：改完点「试运行」（Ctrl+Enter）直接在下方出表格，满意了再保存。

保存时和每次执行时都会走一遍语句校验，所以改库里的 SQL 文本也没用。

### 安全边界

| 风险 | 处理 |
|---|---|
| 注入 | 勾选式只提交字段 `Key`，SQL 片段来自 `ReportFields` 表；SQL 模式的值全部参数化，不拼字符串 |
| 写库 | 报表查询走独立只读连接串 `ReportReadOnly`（`Mode=ReadOnly`），物理上写不进去 |
| 非查询语句 | SQL 模式先剥注释与字符串字面量，再要求以 `SELECT`/`WITH` 开头、禁止分号串联，最后拦 `insert/delete/drop/alter/create/truncate/exec/attach/pragma` 等关键字 |
| 慢查询 | `CommandTimeout = 15`，行数上限 5000，超出标记「已截断」 |
| 越权 | 目录与运行对所有登录用户开放；新建/保存/发布/删除仅 `Admin`（实施工程师） |
| 未发布泄漏 | 草稿只有管理员能打开，医生端目录只列 `IsPublished = true` |

生产环境再往上加一层：给报表库单独建一个只有 `SELECT` 权限的登录账号，只读连接串用它，那样即使校验器被绕过也写不进去。这是润乾这类工具在医院的通行做法。

### 加一个新指标要改什么

只有研发要动，且只动一处：`Data/ReportFieldDefaults.cs` 里加一条 `ReportField`，然后重建库（本项目用 `EnsureCreated`，无迁移）。页面、服务、导出、筛选控件全部按元数据自动长出来。

换库时注意 `m.turnaround` 用了 SQLite 的 `julianday`，切 Oracle 要换成 `(r.AuditedAt - e.CompletedAt) * 24 * 60` 之类的等价写法。

## 与桌面版的关系

两个版本共用同一套业务模型与状态机规则：

| | 桌面版 risdemo | 本项目 riswebdemo |
|---|---|---|
| 技术 | WPF / MVVM | ASP.NET Core MVC / Razor |
| 数据访问 | EF Core + SQLite | EF Core + SQLite |
| 权限 | Service 层 RoleGuard | Service 层守卫 + Claims |
| 场景 | 院内工作站 | 浏览器访问，多端可用 |

## 运行

需要 [.NET 8 SDK](https://dotnet.microsoft.com/download)。

```powershell
dotnet run --project riswebdemo
```

打开 `http://localhost:5018`（端口见 `Properties/launchSettings.json`）。

首次启动会在项目目录自动生成 `ris.db` 并写入种子数据（科室、设备、检查项目、示例患者/检查、默认账号）。

### 说明：本机只有 .NET 10 运行时

项目 `TargetFramework` 为 `net8.0`，并在 `csproj` 中设置了 `<RollForward>LatestMajor</RollForward>`，因此在只有 .NET 10 运行时的机器上也能直接运行。安装了 .NET 8 运行时则会优先使用 8.0。

## 默认账号

| 账号 | 密码 | 姓名 | 角色 |
|---|---|---|---|
| `admin` | `admin123` | 系统管理员 | 管理员 |
| `registrar` | `123456` | 登记员 | 登记员 |
| `tech` | `123456` | 放射技师 | 技师 |
| `doctor` | `123456` | 赵德明 | 诊断医生 |
| `doctor2` / `doctor3` / `doctor4` | `123456` | 李静 / 陈磊 / 周晓阳 | 诊断医生 |
| `auditor` | `123456` | 沈志明 | 审核医生 |
| `auditor2` / `auditor3` | `123456` | 王强 / 赵敏 | 审核医生 |

多医生账号是为了让工作量报表有真实的分布，不是凑数。

首次启动除今天的 5 条演示检查外，还会生成**近 8 周的已审核报告**（约 110 份，覆盖 6 类设备、急诊、阳性、会诊、双签、补充/延迟、修改撤回）。数据由固定随机种子生成，每次重建库结果一致，便于反复演示对比。

不想用默认数据时，关闭程序后删除根目录 `ris.db` 再启动即可重建。

## 目录结构

```
riswebdemo/
├── Controllers/        控制器：只做参数接收、调用服务、跳转
│   └── ReportCenterController.cs   报表目录 / 运行 / 设计器 / 预览接口
├── Data/               AppDbContext、种子数据
│   └── ReportFieldDefaults.cs      可统计字段元数据与默认报表（加指标只改这里）
├── Models/             实体、枚举、枚举显示映射
├── Services/           业务逻辑、状态机、权限守卫、审计、PACS 模拟、工作量统计
│   └── ReportCenterService.cs      勾选 → SQL 生成 → 执行 → 导出
├── Views/              Razor 视图（Shared/_Layout 为主布局）
│   └── ReportCenter/   Index（目录）/ Run（运行）/ Build（勾选式）/ Sql（SQL 编辑器）
├── wwwroot/
│   ├── css/site.css    设计系统：颜色令牌、组件、响应式
│   └── js/site.js      防重复提交、项目—设备联动
└── Program.cs          DI、认证、中间件管线、启动建库
```

## RIS 与 PACS 的边界

RIS 管流程，PACS 管图像，两者通过检查号关联：

- `ExamNo` 即 **Accession Number**，RIS 与 PACS 对接的业务主键；
- `StudyInstanceUid` 为 DICOM Study Instance UID，推送 Worklist 时生成；
- `Services/PacsService.cs` 模拟申请单下发，做了幂等处理：同一检查只推送一次。

本项目**不解析、不存储 DICOM 图像**。

### 医生阅片怎么调 PACS

调阅的本质是：RIS 把 **StudyInstanceUID** 交给 PACS，由 PACS/阅片器取图渲染。常见三种集成方式：

| 方式 | 做法 | 适用 |
|---|---|---|
| URL 调阅 | 拼参数直接打开 Web 阅片器 | 目前最主流，换 PACS 只改 URL 模板 |
| DICOM Query/Retrieve | C-FIND 查 UID + C-MOVE 把影像推到工作站 | 传统 PACS，桌面端 |
| 厂商控件 | 嵌入 ActiveX / COM / .NET 控件 | 桌面客户端 |

本项目实现的是**第一种**，配置在 `appsettings.json`：

```json
"Pacs": {
  "Mode": "Mock",
  "ViewerUrlTemplate": "http://pacs.hospital.local/viewer/index.html?studyUID={studyUid}&patientId={patientId}&accessionNo={accessionNo}",
  "AeTitle": "RIS_SCU",
  "Host": "10.0.0.21",
  "Port": 104,
  "DestinationAe": "VIEWER_WS"
}
```

- `Mode = Mock`：跳到站内 `/Viewer`，用界面占位说明链路，不依赖任何 PACS，断网可演示；
- `Mode = WebViewer`：按模板拼真实地址，替换 `{studyUid}` `{accessionNo}` `{patientId}` 等占位符。**每家厂商参数名不同，实施时必须照接口文档逐字对齐**，这是最容易出错的地方。

`PacsService.QueryRetrieveAsync` 里留了 C-FIND + C-MOVE 的注释骨架，包含 AE Title、目标工作站、急诊预取等实施要点，需要真实对接时按骨架引入 `fo-dicom` 补全。

**调阅必须留痕**：每次打开阅片页都会写一条「调阅影像」审计（检查号 + 患者 + StudyInstanceUID + 操作人），这是等级评审和《网络安全法》对患者隐私数据访问的要求，也是实施时最容易被漏掉的一项。

## 已知局限

- 单机 SQLite，未做多实例部署与并发压测；
- 使用 `EnsureCreated` 建库，不支持表结构增量迁移（生产应改用 Migrations）；
- 未实现细粒度 RBAC、CSRF 之外的接口鉴权策略与自动化测试；
- PACS 对接为模拟实现，未接真实 DICOM Worklist / Storage 服务；
- 工作量报表按报告审核时间归属统计区间，未做跨月结转与工作量二次审核流程；
- 报表中心的勾选式只支持单数据集单表连接，不支持多数据集联合与子查询（需要复杂查询请用 SQL 模式）；
- 报表中心输出为表格，未做图表；未做「定时执行 / 邮件推送」「按角色或科室的报表级权限」。

## 后续可扩展

- 危急值识别与上报闭环（时间链可追溯）
- 报告质控规则（所见与意见矛盾检测）
- 报告模板库与 PDF 导出
- 检查量、设备利用率等统计报表
- 报表中心增图表视图与定时推送
- 切换到 Oracle / PostgreSQL 并引入 Migrations
