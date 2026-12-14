# AGENTS.md — RimMind-Core

RimMind 的运行时与公共 API 前置（跨模组规则见 `../AGENTS.md`）。Core 负责 LLM 请求、4-Zone 上下文、Agent、ToolCall、游戏事件总线、生命周期、设置和调试基础设施；其他模组只通过公开边界接入。

## Start here

先按变更类型选择入口，不要从全仓搜索开始：

- AI 请求：`Source/Application/Features/Requests/README.md`
- 上下文：`Source/Presentation/Context/README.md`、`Source/Application/Common/Models/Context/ContextBudgetLimit.cs`
- Agent：`Source/Presentation/Agent/PawnAgent.cs`
- 自治分级治理：`Source/Domain/Agent/Policies/AgentAutonomyPolicy.cs`（`AutonomyDomain` / `AutonomyLevel`）
- ToolCall 与渐进式帮助：`Source/Application/Features/Pipeline/Unified/ToolCallDispatchMiddleware.cs`、`Source/Application/Features/Tools/QueryToolHelpTool.cs`
- 主备端点容灾与 Provider 扩展：`Source/Application/Common/Models/Client/BackupEndpointNode.cs`、`Source/Presentation/Settings/IProviderSettingsDrawer.cs`
- 组合、生命周期与游戏事件：`Source/Presentation/Runtime/RimMindCompositionRoot.cs`、`Source/Presentation/Api/RimMindAPI.GameEvents.cs`
- 游戏内调试与可选测试套：`Source/Infrastructure/UI/DebugActions/README.md`、`DevHarness/RimMindDevHarness.csproj`
- Agent 流程实验室：`Source/Infrastructure/UI/AgentFlow/README.md`

## Structure

```text
Source/
├── Domain/          纯模型、值对象和领域规则（0_RimMindDomain.dll）
├── Application/     用例、端口、管线和调度（1_RimMindApplication.dll）
├── Infrastructure/ 客户端、Mechanism、存储、Verse、Harmony 与 UI 实现（2_RimMindCore.dll）
└── Presentation/   公共 API、组合根、运行时和游戏入口（2_RimMindCore.dll）
DevHarness/          可选 QA/Playthrough/Showcase 开发测试程序集（不编入 2_RimMindCore.dll）
```

依赖方向是 Presentation/Infrastructure → Application → Domain。Domain 和 Application 不得引用 Verse、Unity 或 Harmony。

## Main request flow

```text
RimMindAPI.Request → IRequestSubmissionService → RequestSubmissionService
  → IRequestQueue / RequestQueue → IPipeline<LlmRequestContext> → IAIClient
```

后台结果只能通过 `RequestCompletionInbox` 回到主线程。稳定中间件位于 `Application/Features/Pipeline/Unified`，Provider 适配通过 `IProviderSettingsDrawer`、`IHttpRequestDecorator` 与 `IAIClientFactory` 扩展，不在通用 Core 写死具体厂商逻辑。

## Public boundary

子模组使用 `RimMind.Presentation.Api.RimMindAPI`（含 `Request`、`Context`、`Tools`、`Autonomy`、`GameEvents`、`Providers`、`Agent`、`Agents`、`Memory`、`Extensions`、`UI`）、`RimMindSubmodBase<TSettings>`、Domain 模型和公开 Application 契约。不要访问 `RimMind.Core.Internal`、`RimMindCoreMod.Settings`、组合根或具体队列实现。

- **自治分级治理（`RimMindAPI.Autonomy`）**：按六大内置领域（`EmergencySurvival`、`ResourceMarking`、`WorktableBills`、`BlueprintPlacement`、`HighRiskOperations`、`WorkPriorityModification`，另支持自定义字符串域）与三档级别（`Disabled`、`RequireApproval`、`FullAutonomous`）结合 `ToolManifest.RiskLevel` 进行门控。
- **游戏事件与 Comp 注入（`RimMindAPI.GameEvents`）**：Core 统一挂载高频 Harmony 钩子（`SkillRecord.Learn`、`AddHediff`、`IncidentWorker.TryExecute`、`Pawn.Kill`、`FloatMenuMakerMap.GetOptions`、`ThingDef.ResolveReferences`）；子模组通过 `RimMindAPI.GameEvents.Subscribe<T>` 与 `RimMindAPI.GameEvents.RegisterHumanlikeComp<T>(ownerModId)` 接入，不重复 patch 相同 RimWorld 入口。
- **上下文优先级覆盖**：子模组使用 `ContextProviderDef(..., targetScenario: ...)` 注册场景级覆盖，不得在 Core 中硬编码下游场景白/黑名单；预算限制使用显式 `ContextBudgetLimit` 区分比例与绝对 Token。
- **Pawn 存活守卫（`RimMindPawnLookup`）**：所有 Pawn 查询须经 `IsActiveSpawnedColonist` / `IsEligibleColonist` / `IsActiveColonyAnimal` 过滤，销毁时调用 `UncachePawn`。
- **上下文快照与扩展边界**：统一经 `IContextBuilder.BuildSnapshotFromEnvelopeAsync` 构建；不在 Core 装配反思、日规划等下游占位实现。

## Local invariants

- AI 请求异步执行；后台网络请求统一使用 `HttpClient`（禁止后台线程创建 `UnityWebRequest`）；Verse/Unity 副作用仅在主线程发生。
- 生命周期代际退役后旧回调不得产生副作用；扩展与 Provider 生命周期通过 `IExtension.Shutdown()` 统一清理。
- 断路器（`CircuitBreakerMiddleware`）忽略取消与本地配置/短接错误，仅针对真实传输故障计数熔断。
- 伪本地化防御：所有翻译 Key 调用前须经 `Translator.CanTranslate` 守卫并提供英文退化默认值。
- API 密钥和玩家数据不得写入日志；`CoreGenericSeparationContracts` 与 `CrossModBoundaryContracts` 必须零豁免通过。
- Core 全部测试项目累计少于 1000 个发现用例；测试覆盖真实行为、失败边界与并发隔离。

## Smallest useful verification

```bash
dotnet test Tests/RimMindCore.Tests.csproj -c Release -m:2 /p:BuildInParallel=false
dotnet test ArchTests/RimMindCore.ArchTests.csproj -c Release -m:2 /p:BuildInParallel=false
dotnet test IntegrationTests/RimMindCore.Integration.Tests.csproj -c Release -m:2 /p:BuildInParallel=false
dotnet build Source/RimMindCore.csproj -c Release -m:2 /p:BuildInParallel=false
```

## Do not

- 不在 Tick 中遍历全地图小人或直接发起网络请求；不用 `Task.Run` 包装 Verse/Unity 调用。
- 不将 QA/Playthrough/Showcase 夹具编入 `2_RimMindCore.dll`，也不在 `ArchTests` 中加路径豁免。
- 不硬编码 UI 中文（使用 Keyed XML）；不宣称未执行的游戏中 E2E 已通过。
