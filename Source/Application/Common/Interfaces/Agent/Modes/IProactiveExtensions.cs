using RimMind.Application.Common.Interfaces.Agent.Planning;
using RimMind.Application.Common.Interfaces.Agent.Psychology;
using RimMind.Application.Common.Interfaces.Agent.Reflection;

namespace RimMind.Application.Common.Interfaces.Agent.Modes
{
    /// <summary>
    /// Interface for agent modes that support proactive behavior extensions.
    /// Extracted from ProactiveAgentMode so ProactiveBehaviorExecutor depends on
    /// this interface rather than the concrete mode type.
    /// </summary>
    public interface IProactiveExtensions
    {
        IReflectionStrategy? ReflectionStrategy { get; }
        IDailyPlanner? DailyPlanner { get; }
        IPsychologyWatcher? PsychologyWatcher { get; }
    }
}
