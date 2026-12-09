using MelonLoader;
using System.IO;
using UnityEngine;
using QuackAPI.Plugins;
using QuackAPI.Commands;
using QuackAPI.Utilities;
using QuackAPI.API.Features;
using QuackAPI.Events.EventArgs;
using QuackAPI.Events.Handlers;
using QuackAPI.Patches;

[assembly: MelonInfo(typeof(QuackAPI.Bootstrap), "QuackAPI", "0.2.0", "Nexa")]
[assembly: MelonGame("VampireSquid", "Quack Hunters")]

namespace QuackAPI
{
    public sealed class Bootstrap : MelonMod
    {
        private bool _firstUpdate = true;
        private PlayerLogging? _playerLogging;
        private MelonPreferences_Entry<bool>? _debugLogging;
        private MelonPreferences_Entry<bool>? _enableBans;

        public override void OnInitializeMelon()
        {
            var preferences = MelonPreferences.CreateCategory("QuackAPI");
            _debugLogging = preferences.CreateEntry("DebugLogging", false,
                "Debug logging", "Show raw FishNet callbacks and initialization diagnostics.");

            _enableBans = preferences.CreateEntry("EnablePersistentBans", false,
                "Enable persistent bans", "Opt in to enforcing the local ban list in lobbies you host.");
            _playerLogging = new PlayerLogging(message => LoggerInstance.Msg(message), DebugLog);
            Server.Initialize(message => LoggerInstance.Error(message));
            BanManager.Initialize(Path.Combine(Path.GetDirectoryName(Application.dataPath)!, "UserData", "QuackAPI", "bans.tsv"), () => _enableBans?.Value == true);
            CommandRegistry.Initialize();
            Activity.Initialize();
            PluginRegistry.Initialize();
            ServerEvents.SessionChanged += OnSessionChanged;
            ServerEvents.PlayerJoined += OnPlayerJoined;
            ServerEvents.PlayerLeft += OnPlayerLeft;
            ServerEvents.LocalHostChanged += OnLocalHostChanged;
            ServerEvents.PlayerIdentityChanged += OnPlayerIdentityChanged;
            ServerEvents.PlayerSpawned += OnPlayerSpawned;
            ServerEvents.PlayerDespawned += OnPlayerDespawned;
            ServerEvents.KickRequested += OnKickRequested;
            PlayerEvents.Damaged += OnHealthEvent;
            PlayerEvents.Healed += OnHealthEvent;
            PlayerEvents.Died += OnHealthEvent;
            PlayerEvents.HealthReset += OnHealthEvent;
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
            _playerLogging?.Tick();
            BanManager.Tick();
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
            _playerLogging?.Joined(args.Player);
        }

        private void OnLocalHostChanged(object? sender, LocalHostChangedEventArgs args)
        {
            if (args.Player != null)
            {
                DebugLog($"Local host resolved: {args.Player.Id}");
            }
            else
            {
                DebugLog("Local host cleared.");
            }
        }

        private void OnPlayerIdentityChanged(object? sender, PlayerEventArgs args)
        {
            _playerLogging?.IdentityChanged(args.Player);
        }

        private void OnPlayerSpawned(object? sender, PlayerAvatarEventArgs args)
        {
            DebugLog($"Client {args.Player.Id} spawned an avatar.");
        }

        private void OnPlayerDespawned(object? sender, PlayerAvatarEventArgs args)
        {
            DebugLog($"Client {args.Player.Id} lost their avatar.");
        }

        private void OnKickRequested(object? sender, KickRequestedEventArgs args)
        {
            LoggerInstance.Msg($"Kick requested for client {args.Record.ClientId}. Reason: {args.Record.Reason}");
        }

        private void OnHealthEvent(object? sender, PlayerHealthEventArgs args)
        {
            DebugLog($"Client {args.Player.Id}: {args.Kind}, health {args.Health}/{args.MaxHealth}, value {args.Value}");
        }

        private void OnPlayerLeft(object? sender, PlayerEventArgs args)
        {
            _playerLogging?.Left(args.Player);
        }

        public override void OnDeinitializeMelon()
        {
            PluginRegistry.Shutdown();
            CommandRegistry.Shutdown();
            BanManager.Shutdown();
            IdentityHooks.Shutdown();
            NetworkHooks.Shutdown();
            Server.Shutdown();
            Activity.Shutdown();
            Gameplay.Shutdown();
            _playerLogging = null;
            ServerEvents.SessionChanged -= OnSessionChanged;
            ServerEvents.PlayerJoined -= OnPlayerJoined;
            ServerEvents.PlayerLeft -= OnPlayerLeft;
            ServerEvents.PlayerIdentityChanged -= OnPlayerIdentityChanged;
            ServerEvents.PlayerSpawned -= OnPlayerSpawned;
            ServerEvents.PlayerDespawned -= OnPlayerDespawned;
            ServerEvents.KickRequested -= OnKickRequested;
            PlayerEvents.Damaged -= OnHealthEvent;
            PlayerEvents.Healed -= OnHealthEvent;
            PlayerEvents.Died -= OnHealthEvent;
            PlayerEvents.HealthReset -= OnHealthEvent;
            ServerEvents.LocalHostChanged -= OnLocalHostChanged;
            LoggerInstance.Msg("QuackAPI shutting down.");
        }
    }
}
