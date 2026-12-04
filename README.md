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

### 角色与权限

| 角色 | 代码值 | 可访问功能 |
|---|---|---|
| 管理员 | `Admin` | 全部 |
| 登记员 | `Registrar` | 患者管理、检查登记、检查工作台（预约） |
| 技师 | `Technician` | 检查工作台（开始/完成） |
| 诊断医生 | `Doctor` | 检查工作台、报告编写 |
| 审核医生 | `Auditor` | 检查工作台、报告审核 |

权限有两道：Controller 上的 `[Authorize(Roles=...)]` 控制入口，Service 层守卫控制动作，界面隐藏只是体验优化，不承担安全职责。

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

| 账号 | 密码 | 角色 |
|---|---|---|
| `admin` | `admin123` | 管理员 |
| `registrar` | `123456` | 登记员 |
| `tech` | `123456` | 技师 |
| `doctor` | `123456` | 诊断医生 |
| `auditor` | `123456` | 审核医生 |

不想用默认数据时，关闭程序后删除根目录 `ris.db` 再启动即可重建。

## 目录结构

```
riswebdemo/
├── Controllers/        控制器：只做参数接收、调用服务、跳转
├── Data/               AppDbContext、种子数据
├── Models/             实体、枚举、枚举显示映射
├── Services/           业务逻辑、状态机、权限守卫、审计、PACS 模拟
├── Views/              Razor 视图（Shared/_Layout 为主布局）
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

## 已知局限

- 单机 SQLite，未做多实例部署与并发压测；
- 使用 `EnsureCreated` 建库，不支持表结构增量迁移（生产应改用 Migrations）；
- 未实现细粒度 RBAC、CSRF 之外的接口鉴权策略与自动化测试；
- PACS 对接为模拟实现，未接真实 DICOM Worklist / Storage 服务。

## 后续可扩展

- 危急值识别与上报闭环（时间链可追溯）
- 报告质控规则（所见与意见矛盾检测）
- 报告模板库与 PDF 导出
- 检查量、设备利用率等统计报表
- 切换到 Oracle / PostgreSQL 并引入 Migrations
