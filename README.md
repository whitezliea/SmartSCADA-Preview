# SmartSCADA-Preview

基于 WPF 的工业 SCADA 监控与集成平台 Demo，面向面试展示工业软件开发中的分层架构、设备通信抽象、模拟器可替换、Tag 驱动数据采集、报警闭环和 MES 集成能力。

## 系统定位

> 一个基于 WPF 的工业设备监控与集成平台 Demo，支持通过工业通信协议接入 PLC 与视觉控制系统，通过统一的 Tag 和设备抽象实现状态监控、控制命令下发、报警处理，并通过 REST API 与 MES 系统进行生产数据交互。

### 系统明确不做什么

| 不做 | 原因 |
|---|---|
| 运动控制 | 伺服、插补、多轴同步等实时逻辑由 PLC 完成，SCADA 只下发高层命令 |
| 安全联锁 | 急停、光栅、互锁保护由 PLC 安全程序 + 硬件回路完成 |
| 视觉算法 | 图像处理、缺陷检测算法由外部视觉控制器完成，SCADA 只负责控制和结果采集 |
| 完整 MES | 只实现工单获取、生产结果/检测结果/报警上传的有限 API 交互 |
| 完整 Historian | MVP 阶段只记录操作/通信/报警/检测/MES 日志，不做复杂趋势分析 |

## 架构设计

系统采用**分层 + 外部适配器**架构，核心原则是：Application 定义接口，Infrastructure / Communication / Simulator 提供实现，上层不依赖具体协议和外部系统。

```
                      ┌──────────────────────┐
                      │     WPF UI (App)      │
                      │  MVVM + CommunityToolkit│
                      │  Dashboard / Monitor /  │
                      │  Alarm / Vision / MES   │
                      └───────────┬────────────┘
                                  │
                      ┌───────────▼────────────┐
                      │   Application Layer    │
                      │  接口定义 + 用例编排     │
                      │  Tag / Device / Alarm   │
                      │  Vision / MES / Runtime │
                      └───────────┬────────────┘
                                  │
                      ┌───────────▼────────────┐
                      │      Domain Layer       │
                      │  核心实体 / 值对象 / 规则  │
                      │  (零依赖)               │
                      └─────────────────────────┘
                                  ▲
              ┌───────────────────┼───────────────────┐
              │                   │                   │
    ┌─────────┴───────┐  ┌───────┴────────┐  ┌───────┴────────┐
    │ Infrastructure  │  │ Communication  │  │   Simulator    │
    │ 数据库 / 日志    │  │ PLC / 视觉 /    │  │ 虚拟 PLC       │
    │ 配置 / MES API  │  │ Modbus / MQTT  │  │ 虚拟视觉       │
    │ Repository      │  │ OPC UA / S7    │  │ Fake MES       │
    └─────────────────┘  └────────────────┘  └────────────────┘
```

### 编译期依赖关系

```
SmartScada.Domain           → 无依赖
SmartScada.Application      → SmartScada.Domain
SmartScada.Infrastructure   → SmartScada.Application + SmartScada.Domain
SmartScada.Communication    → SmartScada.Application + SmartScada.Domain
SmartScada.Simulator         → SmartScada.Application + SmartScada.Domain
SmartScada.App              → 全部项目（仅启动时用于 DI 注册）
SmartScada.Tests             → 按测试需要引用
```

### 禁止的依赖

- `Application` → `Infrastructure` / `Communication` / `Simulator`
- `Communication` ↔ `Infrastructure`（双向禁止）
- `Domain` → 任何其他项目

### 关键设计原则

1. **UI 不直接访问 PLC 地址或通信协议** — 所有数据通过 Tag 抽象获取
2. **Application 定义接口，编排业务流程** — 不依赖具体实现
3. **Communication 只做协议级转换** — 不做业务决策、不做持久化
4. **Infrastructure 不做现场设备通信** — 只做数据库、日志、配置、MES/WCS API
5. **Simulator 与 Communication 实现同一组接口** — 通过 DI 切换 Demo/真实模式
6. **Communication ↔ Infrastructure 零耦合** — 避免循环依赖

## 项目模块

| 项目 | 职责 | 框架依赖 |
|---|---|---|
| `SmartScada.Domain` | 核心实体 (Device / Tag / Alarm / InspectionResult / WorkOrder)、值对象、领域规则 | 无 |
| `SmartScada.Application` | 接口定义 (IDeviceQueryService / ITagQueryService / IMesApplicationService 等) 与用例编排 | `Microsoft.Extensions.Logging.Abstractions` |
| `SmartScada.Communication` | 真实现场设备协议适配器：Modbus TCP 完整实现、MQTT、OPC UA / Siemens S7 / Serial 骨架 | `Microsoft.Extensions.DI` / `Configuration` |
| `SmartScada.Infrastructure` | SQLite (EF Core)、Serilog 日志、配置管理、MES REST API、报警评估/持久化、Historian、事件总线 | `EF Core Sqlite` |
| `SmartScada.Simulator` | 虚拟 PLC / 视觉 / MES / 报警 / 产线状态，全部实现 Application 接口 | 无特殊依赖 |
| `SmartScada.App` | WPF MVVM 界面 (CommunityToolkit.Mvvm)、DI 组合根、启动流程、多页面导航 | `CommunityToolkit.Mvvm` / `Serilog.AspNetCore` |
| `SmartScada.Tests` | 单元测试 | `xUnit` |

### Communication 核心能力

- **Modbus TCP** 完整协议适配器 — 支持地址解析 (1:00001 格式)、功能码路由、批量读写
- **MQTT** 协议适配器 — 支持 Topic 映射、JSON Payload 路径提取 (JsonPath)
- **OPC UA / S7 / Serial** 协议骨架 — 目录和接口就绪，可快速扩展
- **统一抽象** `ICommunicationAdapter` → `IPollingProtocolAdapter` / `ISubscriptionProtocolAdapter` / `IWritableProtocolAdapter`
- **Tag 数据管线** — `ScaleOffsetProcessor` → `QualityNormalizeProcessor` → Tag 缓存更新 → 订阅回调分发
- **扫描调度** — 按 Tag 配置的 `ScanRateMs` 自动分组，多设备并行扫描
- **连接管理** — `PlcConnectionSupervisor` 提供心跳、自动重连、通信健康诊断
- **协议级数据清洗** — 类型转换、字节序处理、质量码转换、时间戳补齐、通信异常标准化

### Infrastructure 核心能力

- **SQLite** 持久化 — EF Core DbContext，包含 SystemLogs / TagHistory / EventHistory / MesUploadTasks 四张表
- **Serilog** 结构化日志 — Console + File (按日滚动) + Debug 三路输出，保留 Module / CallerMemberName 上下文
- **MES REST API** — `MesHttpService` + `MesUploadQueueService` + `MesUploadWorker` 提供异步上传、失败重试和离线缓存队列
- **报警引擎** — `AlarmEvaluationService` 基于规则评估 + `AlarmStateStore` 管理 Active/Acknowledged/Cleared 状态流转
- **Historian** — `TagHistorySubscriber` 按逐 Tag 策略 (周期/死区/质量变化) 归档 Tag 历史，`ArchivePolicyEvaluator` 独立清理
- **配置管理** — JSON 文件配置 + `CommunicationConfigManagementService` 支持配置验证、导入导出和热更新

### Simulator 核心能力

- **PLC 模拟器** — 内存 Tag 表、Start/Stop/Reset 命令响应、随机设备状态迁移、读写延迟模拟
- **Vision 模拟器** — 周期产生 OK/NG 检测结果、随机缺陷类型、Recipe 切换模拟
- **MES 模拟器** — 虚拟工单返回、接收 ProductionResult / InspectionResult / Alarm 上传
- **产线模拟器** — `SimulatorRuntimeLoopService` 编排设备 → 视觉 → MES 的完整时序闭环
- **场景脚本** — `SimulatorScenarioScriptRunner` 支持编程模拟断线、报警风暴、多配方切换等场景

## 技术栈

| 类别 | 技术选型 |
|---|---|
| 运行时 | .NET 10 |
| UI 框架 | WPF (Windows Desktop) |
| MVVM 框架 | CommunityToolkit.Mvvm 8.4 (Source Generators) |
| DI 容器 | Microsoft.Extensions.Hosting / DependencyInjection |
| 数据库 | SQLite (Entity Framework Core) |
| 日志 | Serilog (Console + File + Debug Sinks) |
| 工业协议 | Modbus TCP (完整) / MQTT / OPC UA (骨架) / S7 (骨架) |
| 配置 | appsettings.json + JSON Config Files |
| 测试 | xUnit |

## 项目结构

```
SmartSCADA-Preview/
├── SmartScada.Domain/           # 领域模型层
│   ├── Common/                  # Entity<TId>, ValueObject, Result, DomainEvent
│   ├── Devices/                 # Device, DeviceId, DeviceStatus, DeviceCommand
│   ├── Tags/                    # Tag, TagDefinition, TagValue, TagQuality, TagDataType
│   ├── Alarms/                  # Alarm, AlarmLevel, AlarmStatus
│   ├── Vision/                  # InspectionResult, InspectionStatus, Recipe, DefectInfo
│   ├── Mes/                     # WorkOrder, ProductionResult, WorkOrderStatus
│   └── Logs/                    # LogLevel, LogEntry
│
├── SmartScada.Application/      # 应用服务层（接口 + 用例）
│   ├── Interfaces/
│   │   ├── Devices/             # IDeviceQueryService, IDeviceCommandService
│   │   ├── Tags/                # ITagQueryService, ITagWriteService, ITagSubscriptionService
│   │   ├── Alarms/              # IAlarmQueryService, IAlarmCommandService, IAlarmEvaluationService
│   │   ├── Vision/              # IVisionApplicationService, IInspectionResultWorkflowService
│   │   ├── Mes/                 # IMesApplicationService, IMesUploadQueueService
│   │   ├── Communication/       # ICommunicationRuntimeService, ICommunicationHealthService
│   │   ├── Runtime/             # ISystemRuntimeService, IRuntimeEventBus, IProductionContextService
│   │   ├── Logs/                # ILogQueryService, IAppRuntimeLogService, ScadaLogger
│   │   ├── Simulator/           # ISimulatorControlService, ISimulatorRuntimeLoopService
│   │   └── History/             # IHistorianQueryService, TagHistoryPointDto
│   └── UseCases/                # 用例（InitializeSystem / StartProduction / AcknowledgeAlarm 等）
│
├── SmartScada.Communication/    # 真实设备通信适配器
│   ├── Abstractions/            # ICommunicationAdapter, IPollingProtocolAdapter, 协议枚举
│   ├── Modbus/                  # ModbusTcpProtocolAdapter, ModbusAddressParser
│   ├── Mqtt/                    # MqttProtocolAdapter, MqttTopicMapper, MqttPayloadParser
│   ├── OpcUa/                   # OpcUaProtocolAdapterStub
│   ├── S7/                      # S7MockProtocolAdapter, S7AddressParser
│   ├── Serial/                  # SerialProtocolAdapterStub
│   ├── Pipeline/                # ITagSampleProcessor → ScaleOffset + QualityNormalize
│   ├── Runtime/                 # PlcScanScheduler, PlcScanGroup, PlcTagCache, TagIngestionPipeline
│   ├── Diagnostics/             # PlcCommunicationHealthService, CommunicationDeviceTestService
│   └── Configuration/           # CommunicationOptions, PlcOptions, PlcDeviceOptions
│
├── SmartScada.Infrastructure/   # 基础设施实现
│   ├── Storage/Db/              # SmartScadaDbContext (EF Core), SystemLogEntity, TagHistoryEntity
│   ├── Storage/Historian/       # TagHistorySubscriber, TagArchivePolicy, HistorianBatchWriter
│   ├── Storage/Mes/             # SqliteMesUploadTaskRepository
│   ├── Storage/Logs/            # SystemLogRepository, OperationAuditRepository
│   ├── Storage/Events/          # EventHistoryWriter
│   ├── Alarms/                  # AlarmEvaluationService, AlarmStateStore, CommunicationAlarmService
│   ├── Mes/                     # MesHttpService, MesUploadWorker, MesUploadQueueService
│   ├── Logging/                 # LogService, AppRuntimeLogService
│   ├── Configuration/           # ConfigService, CommunicationConfigManagementService
│   └── Runtime/                 # SystemRuntimeService, RuntimeEventBus
│
├── SmartScada.Simulator/        # 模拟器（实现 Application 接口）
│   ├── PlcSimulator/            # PlcSimulatorService
│   ├── VisionSimulator/         # VisionSimulatorService
│   ├── MesSimulator/            # MesSimulatorService
│   ├── Alarms/                  # SimulatedAlarmService
│   ├── Runtime/                 # SimulatorRuntimeLoopService, SimulatorControlService
│   └── TestData/                # DemoDeviceSeed, DemoTagSeed, DemoVisionSeed, DemoAlarmSeed
│
├── SmartScada.App/              # WPF 客户端
│   ├── Views/
│   │   ├── Shell/               # MainShellView, TopStatusBar, NavigationBar, BottomMessageBar
│   │   ├── Pages/
│   │   │   ├── Dashboard/       # 总览：工单 / 设备 / Tag / 报警 / 视觉结果
│   │   │   ├── Devices/         # 设备监控：状态 / 连接 / 命令
│   │   │   ├── Tags/            # Tag 实时表格
│   │   │   ├── Alarms/          # 报警中心：活跃报警 + 历史
│   │   │   ├── Vision/          # 视觉控制：启动 / 暂停 / Recipe / 结果
│   │   │   ├── Mes/             # MES 集成：工单 / 上传任务 / API 日志
│   │   │   ├── Logs/            # 系统日志
│   │   │   ├── History/         # Tag 趋势历史
│   │   │   ├── Simulator/       # 模拟器控制面板
│   │   │   └── Settings/        # 系统配置
│   │   └── Startup/             # 启动窗口（模式选择）
│   ├── ViewModels/              # MVVM ViewModels (CommunityToolkit.Mvvm)
│   ├── Models/                  # 导航模型 / 展示模型 / 枚举
│   ├── Services/                # NavigationService, DialogService, ToastService
│   ├── Messages/                # MVVM 消息 (TagValueChanged, AlarmRaised 等)
│   ├── Behaviors/               # AutoScroll, DataGridSelectedItems, TextBoxCommit
│   ├── Resources/               # 样式 / 转换器 / 模板 / 主题
│   ├── Bootstrapper/            # AppStartup, StartupRuntimeSelection
│   └── config/                  # appsettings.json + communication/ 配置
│
├── SmartScada.Tests/            # 单元测试
│   └── Simulator/               # 模拟器集成测试
│
└── mydoc/                       # 设计文档
    └── wpf_scada_design_document_with_communication.md
```

## 快速开始

### 前置要求

- .NET 10 SDK
- Windows 10+ (WPF 依赖)

### 运行

```bash
# 克隆仓库
git clone <repo-url>
cd SmartSCADA-Preview

# 还原依赖并运行（默认模拟器模式）
dotnet run --project SmartScada.App
```

启动后出现模式选择窗口：
- **模拟器演示配置** — 无需任何硬件，完整跑通 Demo 业务闭环
- **真实 PLC 模式** — 需配置 `config/communication/devices.json` 中的 PLC 连接参数

### 运行测试

```bash
dotnet test
```

## Demo 业务闭环

系统无论运行在模拟器模式还是真实设备模式，均能演示以下完整闭环：

1. 启动系统 → 加载配置 → 根据模式注入 Simulator 或 Communication 实现
2. 从 MES 获取当前工单 → Dashboard 显示工单信息
3. 连接 PLC → 设备状态变更为 Connected → Tag 数据开始实时刷新
4. 操作员点击 Start → `MachineControlService` → `IPlcCommandClient.WriteStartRequestAsync()` → PLC 状态变更为 Running
5. 视觉系统启动检测 → 周期性产生 OK / NG 结果 → Dashboard 实时更新计数
6. NG 出现 → `AlarmService` 生成 Critical 报警 → Alarm Center 弹窗 + 列表显示
7. 检测结果 / 生产结果 / 报警事件 → 自动上传 MES
8. 操作员确认报警 → 报警状态从 Active → Acknowledged
9. Logs 页面记录完整操作、通信、报警、MES 交互日志
10. Settings 页面显示当前运行模式，展示模式切换机制

## 架构亮点

- **依赖倒置** — Application 层定义接口，Communication / Infrastructure / Simulator 实现接口，UI 和业务层零依赖具体协议
- **Tag 驱动** — UI 操作的是 `Machine.Running` 这样的业务名，而非 `D100` 或 `M10` PLC 地址
- **真实 / 模拟可替换** — `ModbusTcpDeviceClient` 和 `SimulatedDeviceClient` 实现同一个 `IDeviceClient`，通过 appsettings 中的 `Simulator.Enabled` 一键切换
- **Communication ↔ Infrastructure 零耦合** — 现场设备协议与企业系统 API 严格分离，避免循环依赖
- **数据管线** — Tag 从原始读取到业务展示经过 Scale/Offset → Quality Normalize → Cache → Subscription 完整管线
- **扫描调度引擎** — 按 Tag 配置的扫描周期自动分组，避免快慢 Tag 相互阻塞
- **编码质量** — CommunityToolkit.Mvvm Source Generators 减少样板代码，nullable enabled，Result 模式统一错误处理

## 扩展路径

| 当前状态 | 扩展方向 |
|---|---|
| Modbus TCP 完整实现 | 接入真实 Modbus 设备；实现 OPC UA / S7 完整驱动 |
| 单设备演示 | `IPlcDriverManager` 已支持多设备，扩展配置即可 |
| 基础报警规则 | 扩展为规则引擎，支持表达式条件、报警抑制、升级策略 |
| MES 基础上传 | 已内置离线缓存队列 + 重试 Worker，可接入真实 MES |
| 本地 SQLite | 切换为 SQL Server / PostgreSQL / TimescaleDB |
| 文件日志 | 已通过 `IAppLogService` 抽象，可接入 OpenTelemetry / Seq |
| 模拟器内循环 | 可扩展为独立进程 TCP Server 模拟真实 PLC / MES |

## License

参见 [LICENSE.txt](./LICENSE.txt)
