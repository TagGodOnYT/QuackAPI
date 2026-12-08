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

        public override void OnInitializeMelon()
        {
            Server.Initialize(message => LoggerInstance.Error(message));
            ServerEvents.SessionChanged += OnSessionChanged;
            ServerEvents.PlayerJoined += OnPlayerJoined;
            ServerEvents.PlayerLeft += OnPlayerLeft;
            ServerEvents.LocalHostChanged += OnLocalHostChanged;
            NetworkHooks.Initialize(message => LoggerInstance.Msg(message), message => LoggerInstance.Error(message));
            LoggerInstance.Msg("QuackAPI initialized.");
        }

        public override void OnUpdate()
        {
            if (_firstUpdate)
            {
                _firstUpdate = false;
                LoggerInstance.Msg("Unity update callback is running.");
            }

            Server.Tick();
        }

        private void OnSessionChanged(object? sender, SessionChangedEventArgs args)
        {
            LoggerInstance.Msg($"Session: {args.Previous} -> {args.Current}");
        }

        private void OnPlayerJoined(object? sender, PlayerEventArgs args)
        {
            LoggerInstance.Msg($"Player joined: {args.Player.Id} (host: {args.Player.IsHost})");
        }

        private void OnLocalHostChanged(object? sender, LocalHostChangedEventArgs args)
        {
            LoggerInstance.Msg(args.Player == null ? "Local host cleared." : $"Local host resolved: {args.Player.Id}");
        }

        private void OnPlayerLeft(object? sender, PlayerEventArgs args)
        {
            LoggerInstance.Msg($"Player left: {args.Player.Id}");
        }

        public override void OnDeinitializeMelon()
        {
            NetworkHooks.Shutdown();
            Server.Shutdown();
            ServerEvents.SessionChanged -= OnSessionChanged;
            ServerEvents.PlayerJoined -= OnPlayerJoined;
            ServerEvents.PlayerLeft -= OnPlayerLeft;
            ServerEvents.LocalHostChanged -= OnLocalHostChanged;
            LoggerInstance.Msg("QuackAPI shutting down.");
        }
    }
}
