using RimMind.Application.Common.Constants;
using RimMind.Application.Common.Interfaces.Internal;
using RimMind.Domain.Common;
using RimMind.Presentation.Settings;
using RimMind.Presentation.UI;
using RimMind.Presentation.UI.Framework;
using RimMind.Presentation.UI.Layout;
using Verse;

namespace RimMind.Infrastructure.Services.Clients.Player2
{
    /// <summary>
    /// Provider-specific settings UI drawer for Player2, plugged into generic Core via
    /// <see cref="IProviderSettingsDrawer"/> so <see cref="ApiTabDrawer"/> stays vendor-free.
    /// </summary>
    internal sealed class Player2SettingsDrawer : IProviderSettingsDrawer
    {
        private readonly Player2LifecycleService _lifecycle;
        private bool _showApiKey;

        public Player2SettingsDrawer(Player2LifecycleService lifecycle)
        {
            _lifecycle = lifecycle;
        }

        public string Id => "core.provider_settings.player2";
        public string OwnerModId => RimMindOwnerConsts.CoreModId;
        public string ProviderId => AIProviders.Player2;
        public string? NotAvailableTranslationKey => "RimMind.Settings.Player2.NotAvailable";

        public void OnSelected(ISettingsProvider settings)
        {
            _lifecycle.CheckStatusAndNotify();
        }

        public void Draw(Listing_Standard listing, ISettingsProvider s, RimMindLayoutScope? scope = null)
        {
            listing.LabelWithTooltip(UiText.Get("RimMind.Settings.Provider.Player2"), UiText.Get("RimMind.Settings.Player2.Desc"));
            listing.Gap(4f);

            string player2ApiKeyDesc = UiText.Get("RimMind.Settings.Player2.ApiKeyDesc");
            string player2Key = s.ApiKey ?? string.Empty;
            SettingsUIDrawer.DrawSecretField(
                listing,
                UiText.Get("RimMind.Settings.ApiKey") + " (" + UiText.Get("RimMind.Settings.Player2.ApiKeyOptional") + ")",
                ref player2Key,
                ref _showApiKey,
                player2ApiKeyDesc);
            s.ApiKey = player2Key;

            listing.Gap(4f);
            {
                UnityEngine.Rect checkBtnRow = listing.GetRect(28f);
                if (Widgets.ButtonText(checkBtnRow, UiText.Get("RimMind.Settings.Player2.CheckLocal")))
                    _lifecycle.CheckStatusAndNotify();
            }

            listing.Gap(4f);
            string remoteUrlDesc = UiText.Get("RimMind.Settings.Player2.RemoteUrl.Desc");
            listing.LabelWithTooltip(UiText.Get("RimMind.Settings.Player2.RemoteUrl"), remoteUrlDesc);
            string currentRemote = s.GetProviderOption(Player2Defaults.RemoteUrlOptionKey);
            if (string.IsNullOrEmpty(currentRemote))
                currentRemote = Player2Defaults.DefaultRemoteUrl;
            string remoteUrl = listing.TextEntryWithTooltip(currentRemote, remoteUrlDesc);
            s.SetProviderOption(Player2Defaults.RemoteUrlOptionKey, remoteUrl);

            listing.Gap(4f);
            {
                float balance = _lifecycle.CachedBalance;
                string balanceText;
                if (balance >= 0)
                {
                    const string balanceKey = "RimMind.Settings.Player2.BalanceJoules";
                    string formatted = UiText.Format(balanceKey, balance.ToString("F2"));
                    balanceText = formatted == balanceKey ? $"Joules: {balance:F2}" : formatted;
                }
                else
                {
                    balanceText = UiText.Get("RimMind.Settings.Player2.BalanceUnknown", "Balance: unknown");
                }
                listing.Label(balanceText);

                UnityEngine.Rect refreshRow = listing.GetRect(28f);
                if (Widgets.ButtonText(refreshRow, UiText.Get("RimMind.Settings.Player2.RefreshBalance")))
                    _lifecycle.RefreshBalance();
            }
        }
    }
}
