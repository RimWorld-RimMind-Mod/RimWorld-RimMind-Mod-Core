namespace RimMind.Infrastructure.Services.Clients.Player2
{
    internal static class Player2Defaults
    {
        public const string DefaultRemoteUrl = "https://api.player2.game";
        public const string RemoteUrlOptionKey = "player2.remote_url";
        public const int LocalPort = 4315;
        public const int StructuredTimeoutSec = 300;
        public const int StructuredPollingDelayMs = 100;
        public const int BalanceQueryTimeoutSec = 10;
        public const int BalancePollingDelayMs = 100;
        public const int RawRequestTimeoutSec = 30;
        public const int RawRequestPollingDelayMs = 50;
        public const int HealthCheckIntervalMs = 60000;
        public const int MinHealthCheckIntervalSec = 60;
    }
}
