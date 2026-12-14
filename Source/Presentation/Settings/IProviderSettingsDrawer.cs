using RimMind.Application.Common.Interfaces.Extension;
using RimMind.Application.Common.Interfaces.Internal;
using RimMind.Presentation.UI.Layout;
using Verse;

namespace RimMind.Presentation.Settings
{
    /// <summary>
    /// Pluggable settings-panel drawer for a specific AI provider (e.g., Player2 or external model gateways).
    /// Registered via <c>RimMindAPI.Extensions&lt;IProviderSettingsDrawer&gt;()</c> so Core's
    /// <c>ApiTabDrawer</c> stays free of vendor-specific UI and lifecycle wiring.
    /// </summary>
    public interface IProviderSettingsDrawer : IExtension
    {
        string ProviderId { get; }
        string? NotAvailableTranslationKey { get; }
        void Draw(Listing_Standard listing, ISettingsProvider settings, RimMindLayoutScope? scope = null);
        void OnSelected(ISettingsProvider settings);
    }
}
