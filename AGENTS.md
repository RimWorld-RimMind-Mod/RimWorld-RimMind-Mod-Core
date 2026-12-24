# AGENTS.md — RimMind-Core

RimMind 的运行时底座与公共 API 前置，负责 LLM 请求、4-Zone 上下文、Agent、ToolCall、游戏事件总线、生命周期、设置与调试中枢；所有下游模组仅经公开边界接入。

## Navigation & Upward Check

- **Parent / Superproject Check**：涉及跨模组边界、发布或架构决策前，先运行 `git rev-parse --show-superproject-working-tree` 定位上层工作区，并阅读其 `AGENTS.md` 与 `docs/README.md`。
- **模块入口**（按变更类型定位）：
  - AI 请求：`Source/Application/Features/Requests/README.md`
  - 上下文：`Source/Presentation/Context/README.md`、`Source/Application/Common/Models/Context/ContextBudgetLimit.cs`
  - Agent 与自治分级：`Source/Presentation/Agent/PawnAgent.cs`、`Source/Domain/Agent/Policies/AgentAutonomyPolicy.cs`
  - ToolCall 与渐进式帮助：`Source/Application/Features/Pipeline/Unified/ToolCallDispatchMiddleware.cs`、`Source/Application/Features/Tools/QueryToolHelpTool.cs`
  - 主备容灾与 Provider 扩展：`Source/Application/Common/Models/Client/BackupEndpointNode.cs`、`Source/Application/Common/Interfaces/Client/IAIClientSettings.cs`、`Source/Presentation/Settings/IProviderSettingsDrawer.cs`
  - 组合根与游戏事件：`Source/Presentation/Runtime/RimMindCompositionRoot.cs`、`Source/Presentation/Api/RimMindAPI.GameEvents.cs`
  - 调试与可选夹具：`Source/Infrastructure/UI/DebugActions/README.md`、`Source/Infrastructure/UI/AgentFlow/README.md`、`DevHarness/RimMindDevHarness.csproj`

## Structure & Request Flow

```text
Source/
├── Domain/          纯模型与领域规则（0_RimMindDomain.dll）
├── Application/     用例、端口、管线与调度（1_RimMindApplication.dll）
├── Infrastructure/ 客户端、Mechanism、存储、Verse、Harmony 与 UI（2_RimMindCore.dll）
└── Presentation/   RimMindAPI、组合根与运行时入口（2_RimMindCore.dll）
DevHarness/          可选 QA/Playthrough/Showcase 夹具（禁止编入 2_RimMindCore.dll）
```

- 依赖方向：`Presentation / Infrastructure -> Application -> Domain`；Domain 与 Application 严禁引用 Verse、Unity 或 Harmony。
- 请求流：`RimMindAPI.Request -> IRequestSubmissionService -> IRequestQueue -> IPipeline<LlmRequestContext> -> IAIClient`；后台结果仅经 `RequestCompletionInbox` 或 `RimMindAPI.MainThread.Post` 回到主线程。

## Public Boundary & Local Invariants

- 下游模组仅依赖 `RimMindAPI`（`Request`/`Context`/`Tools`/`Autonomy`/`GameEvents`/`Providers`/`Agents`/`Memory`/`Ext`/`UI`）、`RimMindSubmodBase<TSettings>`、Domain 模型与公开 Application 契约（Provider 扩展优先继承 `AIClientFactoryBase` 并消费 `IAIClientSettings`）；禁止访问 `RimMind.Core.Internal`、`RimMindCoreMod.Settings` 或具体队列实现。
- 游戏事件与 Comp 注入统一走 `RimMindAPI.GameEvents.Subscribe<T>` / `RegisterHumanlikeComp<T>`；Pawn 查询须经 `RimMindPawnLookup` 存活过滤；上下文场景覆盖经 `ContextProviderDef(..., targetScenario: ...)` 注册，不在 Core 硬编码下游场景或厂商逻辑。
- 后台网络统一使用 `HttpClient`（禁止后台线程创建 `UnityWebRequest`）；断路器忽略取消与本地短接错误；翻译 Key 须经 `Translator.CanTranslate` 守卫并提供英文默认值；日志凭据经 `LogSecretRedactor` 脱敏。
- `CoreGenericSeparationContracts` 与 `CrossModBoundaryContracts` 必须零豁免通过；Core 全部测试项目发现用例累计低于 1000。
- `CLAUDE.md` 是指向 `AGENTS.md` 的 Git 符号链接，只编辑 `AGENTS.md`。

## Smallest Useful Verification

```bash
dotnet test Tests/RimMindCore.Tests.csproj -c Release -m:2 /p:BuildInParallel=false
dotnet test ArchTests/RimMindCore.ArchTests.csproj -c Release -m:2 /p:BuildInParallel=false
dotnet test IntegrationTests/RimMindCore.Integration.Tests.csproj -c Release -m:2 /p:BuildInParallel=false
dotnet build Source/RimMindCore.csproj -c Release -m:2 /p:BuildInParallel=false
```

## Do Not

- 不在 Tick 中全图遍历小人或发起同步网络请求；不用 `Task.Run` 包装 Verse/Unity 副作用。
- 不将 `DevHarness/` 夹具编入 `2_RimMindCore.dll`，也不在 `ArchTests` 添加路径豁免。
- 不硬编码 UI 中文（使用 Keyed XML）；不宣称未执行的实机 E2E 已通过。
