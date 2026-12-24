<div align="center">

# RimMind-Core 🧠
### 专为 RimWorld 1.6 & 1.7 打造的底层大模型运行时、上下文编排与 ToolCall 框架

[English](README.md) | **简体中文**

<p>
  <a href="https://rimworldgame.com/"><img src="https://img.shields.io/badge/RimWorld-1.6%20%7C%201.7-brightgreen.svg" alt="RimWorld 1.6 | 1.7"></a>
  <a href="https://github.com/pardeike/Harmony"><img src="https://img.shields.io/badge/Harmony-2.x%20%7C%203.x-blue.svg" alt="Harmony 2.x | 3.x"></a>
  <a href="https://dotnet.microsoft.com/"><img src="https://img.shields.io/badge/.NET-4.8%20%7C%2010.0%20%7C%20C%23%2010-purple.svg" alt="C# 10 / .NET 4.8 | 10.0"></a>
  <a href="https://github.com/RimWorld-RimMind-Mod/RimWorld-RimMind-Mod-Core/actions/workflows/pr-review.yml"><img src="https://github.com/RimWorld-RimMind-Mod/RimWorld-RimMind-Mod-Core/actions/workflows/pr-review.yml/badge.svg" alt="CI 与架构门禁"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/开源协议-MIT-yellow.svg" alt="License: MIT"></a>
</p>

<p><em>RimMind 智能体生态的核心技术基石。</em></p>

</div>

---

## 📖 模块概览

**RimMind-Core** 为整个 RimMind 模组套件提供底层 AI 基础设施、整洁架构运行时（`Domain` / `Application` / `Infrastructure` / `Presentation`）与公共契约边界（`RimMindAPI`）。所有玩法子模组（`Actions`、`Advisor`、`Dialogue`、`Memory`、`Personality`、`Storyteller`、桥接模组 `Bridges` 与 `Extension-ModelService`）均严格且仅依赖 `RimMind-Core` 的公开公共 API。

### 核心特性
- **4-Zone KV-Cache 深度前缀优化**：将不变的世界观与工具规则（Zone 1）及稳定档案（Zone 2）固定在前缀，将滚动历史（Zone 3）与易变状态尾段（Zone 4）隔离在报文末尾，配合显式比例/Token 单位分离的 `ContextBudgetLimit` 与半衰期衰减调度器。
- **三态智能体自治分级治理（`RimMindAPI.Autonomy`）**：按六大内置领域（`EmergencySurvival`、`ResourceMarking`、`WorktableBills`、`BlueprintPlacement`、`HighRiskOperations`、`WorkPriorityModification`，另支持自定义领域）与三档自治级别（`Disabled` 禁用、`RequireApproval` 需审批、`FullAutonomous` 完全自主）结合 `ToolManifest.RiskLevel` 精准门控智能体动作。
- **统一游戏事件总线与可插拔 Provider 适配（`RimMindAPI.GameEvents`、`IProviderSettingsDrawer`）**：在 Core 中统一挂载高频 RimWorld Harmony 钩子（`SkillRecord.Learn`、`AddHediff`、`IncidentWorker.TryExecute`、`Pawn.Kill`、`FloatMenuMakerMap.GetOptions` 及 `RegisterHumanlikeComp<T>()`）；同时在 Domain/Application 层保持供应商无关语义（`ReasoningEffort`、`ContentFiltered`、`ClientQuotaOrAuthFailure`），具体厂商 UI 与请求头扩展通过 `IProviderSettingsDrawer` 与 `IHttpRequestDecorator` 解耦。
- **原生 ToolCall 注册中心与渐进式工具发现（`query_tool_help`）**：强类型工具定义配合 `QueryToolHelpTool` 按需加载详细参数 Schema，大幅压缩常驻 Prompt Token 消耗并彻底杜绝 Markdown 格式解析错误。
- **主备端点容灾与异步优先级请求队列**：纯后台线程执行 HTTP/JSON 请求，内置 `BackupEndpointNode` 主备节点自动故障转移、仅针对真实传输故障计数的 `CircuitBreakerMiddleware` 断路器，并通过 `RequestCompletionInbox` 在主线程安全消费 Unity/Verse 副作用。
- **Pawn 存活与生命周期守卫（`RimMindPawnLookup`）**：提供线程安全的 Pawn 索引与销毁驱逐机制（`IsActiveSpawnedColonist`、`IsEligibleColonist`、`IsActiveColonyAnimal`、`UncachePawn`），杜绝阵亡、离图或囚犯 Pawn 产生幽灵请求。
- **F8 游戏内开发者中枢**：按 `F8` 随时呼出控制中心，支持毫秒级端点测速、队列暂停/清空、自治策略调优与小人上下文报文检视。

---

## 🎮 实机特性展示

![RimMind-Core 实机展示](docs/images/showcase.jpg)
*游戏内 F8 调试中心界面：玩家与开发者可实时测试 AI 连通性、观察 Token 前缀缓存效率，并平滑微调并发参数。*

---

## 🏛️ 系统架构与单向依赖

```mermaid
flowchart TD
    subgraph Submodules ["依赖子模块"]
        Actions["RimMind-Actions"]
        Advisor["RimMind-Advisor"]
        Dialogue["RimMind-Dialogue"]
        Memory["RimMind-Memory"]
        Personality["RimMind-Personality"]
        Storyteller["RimMind-Storyteller"]
        ModelService["RimMind-Extension-ModelService"]
    end

    subgraph Core ["RimMind-Core 核心层 (整洁架构)"]
        API["Presentation: 公共 API (RimMindAPI & RimMindPawnLookup)"]
        Autonomy["Application: 三层自治分级治理"]
        Context["Application: 4-Zone 上下文编排引擎"]
        Queue["Application: 优先级队列与断路器"]
        ToolRegistry["Application: ToolCall 注册中心与 query_tool_help"]
        F8Hub["Infrastructure: F8 调试中心与 Mechanism 执行器"]
    end

    subgraph Network ["网络层 (后台线程)"]
        ClientFactory["IAIClientFactory / 工厂服务"]
        OpenAI["OpenAI 兼容端点 + BackupEndpointNode 主备容灾"]
        Adapters["可插拔 Provider 适配器 (IProviderSettingsDrawer)"]
    end

    Submodules -->|仅依赖公共 API| API
    API --> Autonomy
    API --> Context
    API --> Queue
    API --> ToolRegistry
    F8Hub --> Queue
    Queue --> ClientFactory
    ClientFactory --> OpenAI
    ClientFactory --> Adapters
```

---

## 🛠️ 安装与模组加载顺序

在 RimWorld 模组管理器中，确保 `RimMind-Core` 紧随 Harmony 和原版 Core 加载：

```text
1. Harmony
2. Core (RimWorld 原版)
3. RimMind-Core
4. [其他 RimMind 子模组，按需任意组合启用]
```

---

## ⚙️ 核心设置项

位于 **选项 -> Mod 设置 -> RimMind-Core**：

| 设置项 | 默认值 | 说明 |
|---|---|---|
| **AI Provider** | `openai` | 支持 OpenAI 兼容端点、DeepSeek、Player2 与扩展网关 |
| **API 端点与备用节点** | `https://api.openai.com/v1` | 主 OpenAI Chat Completions URL 及 `BackupEndpointNode` 自动故障转移列表 |
| **模型名称** | `gpt-4o-mini` | 目标大语言模型标识符（如 `gpt-4o-mini`、`deepseek-chat`、本地 Ollama 模型等） |
| **智能体自治策略** | 按领域分级 | 独立配置六大领域（`EmergencySurvival`/`ResourceMarking`/`WorktableBills`/`BlueprintPlacement`/`HighRiskOperations`/`WorkPriorityModification`）的自治级别（`Disabled`/`RequireApproval`/`FullAutonomous`） |
| **最大并发请求数** | `3` | 同时发送给大模型的请求上限（1~10） |
| **请求超时** | `120s` | 等待 AI 响应的最大超时时限（10s~300s） |
| **请求悬浮窗** | `Enabled` | 屏幕右下角实时显示请求处理状态与迷你胶囊（默认开启） |
| **详细调试日志** | `Disabled` | 输出完整报文跟踪日志至 `Player.log`（默认关闭） |

---

## 🧪 开发者测试指南

在仓库根目录下运行单元测试与架构守护契约测试：

```bash
# 运行单元测试、架构契约测试与集成测试
dotnet test Tests/RimMindCore.Tests.csproj -c Release
dotnet test ArchTests/RimMindCore.ArchTests.csproj -c Release
dotnet test IntegrationTests/RimMindCore.Integration.Tests.csproj -c Release

# 构建正式 Core DLL 与可选 DevHarness 测试程序集
dotnet build Source/RimMindCore.csproj -c Release
dotnet build DevHarness/RimMindDevHarness.csproj -c Release
```

---

## 📜 开源协议

本项目采用 [MIT License](LICENSE) 开源许可证。
