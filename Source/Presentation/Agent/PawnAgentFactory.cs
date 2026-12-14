using System;
using RimMind.Application.Common.Interfaces;
using RimMind.Application.Common.Interfaces.Abstractions;
using RimMind.Application.Common.Interfaces.Agent;
using RimMind.Application.Common.Interfaces.Agent.Perception;
using RimMind.Application.Common.Interfaces.Agent.Psychology;
using RimMind.Application.Common.Interfaces.Async;
using RimMind.Application.Common.Interfaces.Extension;
using RimMind.Application.Common.Interfaces.Internal;
using RimMind.Application.Features.Agent.InnerVoice;
using Verse;

namespace RimMind.Presentation.Agent
{
    public class PawnAgentFactory : IPawnAgentFactoryVerse
    {
        private readonly IAgentTickSettings? _tickSettings;
        private readonly IAgentBus _agentBus;
        private readonly IActionExecutor _actionExecutor;
        private readonly ILogSink? _log;
        private readonly IExtensionRegistry<IPerceptionSource>? _perceptionSourceRegistry;
        private readonly InnerVoiceHandler? _innerVoiceHandler;
        private readonly IPsychologyWatcher? _psychologyWatcher;
        private readonly ITickProvider _tickProvider;
        private readonly ICompletionFence _completionFence;

        internal IAgentTickSettings? TickSettings => _tickSettings;
        internal IAgentBus AgentBus => _agentBus;
        internal IActionExecutor ActionExecutor => _actionExecutor;
        internal ILogSink? LogSink => _log;
        internal InnerVoiceHandler? InnerVoiceHandler => _innerVoiceHandler;
        internal IPsychologyWatcher? PsychologyWatcher => _psychologyWatcher;
        internal ITickProvider TickProvider => _tickProvider;
        internal ICompletionFence CompletionFence => _completionFence;
        internal IExtensionRegistry<IPerceptionSource>? PerceptionSourceRegistry => _perceptionSourceRegistry;

        internal PawnAgentFactory(
            IAgentTickSettings? tickSettings,
            IAgentBus agentBus,
            IActionExecutor actionExecutor,
            InnerVoiceHandler? innerVoiceHandler,
            IPsychologyWatcher? psychologyWatcher,
            ITickProvider tickProvider,
            ILogSink? log,
            IExtensionRegistry<IPerceptionSource>? perceptionSourceRegistry,
            ICompletionFence completionFence)
        {
            _tickSettings = tickSettings;
            _agentBus = agentBus;
            _actionExecutor = actionExecutor;
            _innerVoiceHandler = innerVoiceHandler;
            _psychologyWatcher = psychologyWatcher;
            _tickProvider = tickProvider ?? throw new ArgumentNullException(nameof(tickProvider));
            _log = log;
            _perceptionSourceRegistry = perceptionSourceRegistry;
            _completionFence = completionFence ?? throw new ArgumentNullException(nameof(completionFence));
        }

        public IPawnAgent Create(Pawn pawn, IAgentBus agentBus)
        {
            var agent = new PawnAgent(pawn, _tickSettings!, agentBus, log: _log);
            WireCollaborators(agent, agentBus);
            return agent;
        }

        /// <summary>
        /// Single collaborator-building path shared by <see cref="Create"/> and save/load deserialization,
        /// ensuring <see cref="IPerceptionSource"/> registry and runtime completion fence are always wired.
        /// </summary>
        internal void WireCollaborators(PawnAgent agent, IAgentBus? agentBus = null)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            var bus = agentBus ?? _agentBus;
            agent.RebuildCollaborators(
                new PawnPerceiver(agent, bus, _perceptionSourceRegistry),
                new PawnThinker(agent, _tickSettings!, bus, _innerVoiceHandler, _psychologyWatcher, _tickProvider, _log, _completionFence),
                new PawnActor(agent, _actionExecutor),
                new PawnRecorder(agent, bus));
        }

        public void SerializeAgent(ref IPawnAgent? agent, string label)
        {
            // Verse Scribe_Deep.Look requires concrete PawnAgent type, not interface.
            // Encapsulate the type conversion within PawnAgent.Serialize/Deserialize.
            PawnAgent.Serialize(ref agent, label, this);
        }
    }
}
