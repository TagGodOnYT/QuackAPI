using MelonLoader;
using QuackAPI.API.Features;
using QuackAPI.Events.EventArgs;
using QuackAPI.Events.Handlers;

[assembly: MelonInfo(typeof(QuackAPI.Bootstrap), "QuackAPI", "0.1.0", "Nexa")]
[assembly: MelonGame("VampireSquid", "Quack Hunters")]

namespace QuackAPI
{
    public sealed class Bootstrap : MelonMod
    {
        public override void OnInitializeMelon()
        {
            Server.Initialize(message => LoggerInstance.Error(message));
            ServerEvents.SessionChanged += OnSessionChanged;
            ServerEvents.PlayerJoined += OnPlayerJoined;
            ServerEvents.PlayerLeft += OnPlayerLeft;
            LoggerInstance.Msg("QuackAPI initialized.");
        }

        public override void OnUpdate()
        {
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

        private void OnPlayerLeft(object? sender, PlayerEventArgs args)
        {
            LoggerInstance.Msg($"Player left: {args.Player.Id}");
        }

        public override void OnDeinitializeMelon()
        {
            Server.Shutdown();
            ServerEvents.SessionChanged -= OnSessionChanged;
            ServerEvents.PlayerJoined -= OnPlayerJoined;
            ServerEvents.PlayerLeft -= OnPlayerLeft;
            LoggerInstance.Msg("QuackAPI shutting down.");
        }
    }
}
