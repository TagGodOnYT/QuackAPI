using MelonLoader;
using QuackAPI.API.Features;
using QuackAPI.Events.EventArgs;
using QuackAPI.Events.Handlers;
using QuackAPI.Patches;

[assembly: MelonInfo(typeof(QuackAPI.Bootstrap), "QuackAPI", "0.1.0", "Nexa")]
[assembly: MelonGame("VampireSquid", "Quack Hunters")]

namespace QuackAPI
{
    public sealed class Bootstrap : MelonMod
    {
        private bool _firstUpdate = true;
        private MelonPreferences_Entry<bool>? _debugLogging;

        public override void OnInitializeMelon()
        {
            var preferences = MelonPreferences.CreateCategory("QuackAPI");
            _debugLogging = preferences.CreateEntry("DebugLogging", false,
                "Debug logging", "Show raw FishNet callbacks and initialization diagnostics.");

            Server.Initialize(message => LoggerInstance.Error(message));
            ServerEvents.SessionChanged += OnSessionChanged;
            ServerEvents.PlayerJoined += OnPlayerJoined;
            ServerEvents.PlayerLeft += OnPlayerLeft;
            ServerEvents.LocalHostChanged += OnLocalHostChanged;
            ServerEvents.PlayerIdentityChanged += OnPlayerIdentityChanged;
            NetworkHooks.Initialize(DebugLog, message => LoggerInstance.Error(message));
            IdentityHooks.Initialize(DebugLog, message => LoggerInstance.Error(message));
            LoggerInstance.Msg("QuackAPI initialized.");
        }

        public override void OnUpdate()
        {
            if (_firstUpdate)
            {
                _firstUpdate = false;
                DebugLog("Unity update callback is running.");
            }

            Server.Tick();
        }

        private void DebugLog(string message)
        {
            // Nobody needs a live commentary on every packet of duck bureaucracy.
            if (_debugLogging?.Value == true)
            {
                LoggerInstance.Msg($"[DEBUG] {message}");
            }
        }

        private void OnSessionChanged(object? sender, SessionChangedEventArgs args)
        {
            LoggerInstance.Msg($"Session: {args.Previous} -> {args.Current}");
        }

        private void OnPlayerJoined(object? sender, PlayerEventArgs args)
        {
            LoggerInstance.Msg($"Player joined: {args.Player.Id}");
        }

        private void OnLocalHostChanged(object? sender, LocalHostChangedEventArgs args)
        {
            if (args.Player != null)
            {
                LoggerInstance.Msg($"Local host resolved: {args.Player.Id}");
            }
            else
            {
                DebugLog("Local host cleared.");
            }
        }

        private void OnPlayerIdentityChanged(object? sender, PlayerEventArgs args)
        {
            if (args.Player.IdentityReady)
            {
                LoggerInstance.Msg($"Player identity resolved: {args.Player} (Steam identity: {args.Player.SteamId.HasValue})");
            }
            else
            {
                DebugLog($"Player identity cleared: {args.Player.Id}");
            }
        }

        private void OnPlayerLeft(object? sender, PlayerEventArgs args)
        {
            LoggerInstance.Msg($"Player left: {args.Player.Id}");
        }

        public override void OnDeinitializeMelon()
        {
            IdentityHooks.Shutdown();
            NetworkHooks.Shutdown();
            Server.Shutdown();
            ServerEvents.SessionChanged -= OnSessionChanged;
            ServerEvents.PlayerJoined -= OnPlayerJoined;
            ServerEvents.PlayerLeft -= OnPlayerLeft;
            ServerEvents.PlayerIdentityChanged -= OnPlayerIdentityChanged;
            ServerEvents.LocalHostChanged -= OnLocalHostChanged;
            LoggerInstance.Msg("QuackAPI shutting down.");
        }
    }
}
