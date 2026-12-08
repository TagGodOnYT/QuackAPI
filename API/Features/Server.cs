using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using FishNet;
using FishNet.Connection;
using FishNet.Managing;
using QuackAPI.API.Enums;
using QuackAPI.Events.EventArgs;
using QuackAPI.Events.Handlers;
using QuackAPI.Patches;

namespace QuackAPI.API.Features
{
    /// <summary>Local network state and host-owned player connections. Use on the Unity game thread.</summary>
    public static class Server
    {
        private static Dictionary<int, Player> _players = new Dictionary<int, Player>();
        private static IReadOnlyList<Player> _snapshot = Array.AsReadOnly(Array.Empty<Player>());
        private static NetworkManager? _manager;
        private static int _threadId;
        private static readonly Stopwatch PollClock = Stopwatch.StartNew();
        private static long _nextPoll;
        private static int _refreshRequested;
        private static Player? _localHost;

        /// <summary>The local host connection, once FishNet has identified it.</summary>
        public static Player? LocalHost => _localHost != null && _localHost.IsHost ? _localHost : null;
        private static Action<string> _log = _ => { };
        private static string? _lastError;

        public static SessionState State { get; private set; }
        public static bool IsHost => State == SessionState.Host;
        public static bool IsServer => IsHost || State == SessionState.Server;

        /// <summary>True only on the thread that owns the API and Unity objects.</summary>
        public static bool IsGameThread => _threadId != 0 && Thread.CurrentThread.ManagedThreadId == _threadId;

        /// <summary>True when the local host is known and the live network state confirms authority.</summary>
        public static bool HasHostAuthority => IsGameThread && IsHost && _manager != null
            && _manager.IsHostStarted && ReferenceEquals(InstanceFinder.NetworkManager, _manager)
            && LocalHost != null;

        public static int PlayerCount => _snapshot.Count;

        /// <summary>Read-only snapshot of authenticated connections on the local server.</summary>
        public static IReadOnlyList<Player> Players => _snapshot;

        public static Player? GetPlayer(int id)
        {
            return _players.TryGetValue(id, out Player player) ? player : null;
        }

        internal static void Initialize(Action<string> log)
        {
            _threadId = Thread.CurrentThread.ManagedThreadId;
            _log = log;
            _nextPoll = 0;
            RequestRefresh();
        }

        internal static void Tick()
        {
            // Native callbacks request a refresh on the next frame. The fallback catches late host state changes.
            long now = PollClock.ElapsedMilliseconds;
            bool requested = Interlocked.Exchange(ref _refreshRequested, 0) != 0;
            if (!requested && now < _nextPoll)
            {
                return;
            }

            _nextPoll = now + (State == SessionState.Host && LocalHost != null ? 1000 : 100);
            try
            {
                Refresh();
                _lastError = null;
            }
            catch (Exception exception)
            {
                // PRAY this is NEVER TRUE. If networking breaks, fail closed.
                Reset();
                if (_lastError != exception.Message)
                {
                    _lastError = exception.Message;
                    _log($"Unable to refresh network state: {exception}");
                }
            }
        }

        internal static void RequestRefresh()
        {
            Interlocked.Exchange(ref _refreshRequested, 1);
        }

        private static void Refresh()
        {
            NetworkManager? manager = InstanceFinder.NetworkManager;
            NetworkHooks.Observe(manager);
            SessionState next = ReadState(manager);
            SessionState previous = State;
            bool sameManager = ReferenceEquals(_manager, manager);
            var current = new Dictionary<int, Player>();
            var joined = new List<Player>();
            var left = new List<Player>();

            if (manager != null && (next == SessionState.Host || next == SessionState.Server))
            {
                var server = manager.ServerManager;
                if (server != null && server.Started)
                {
                    foreach (NetworkConnection connection in server.Clients.Values)
                    {
                        if (connection == null || !connection.IsAuthenticated || !connection.IsActive || connection.Disconnecting)
                        {
                            continue;
                        }

                        int id = connection.ClientId;

                        // FishNet can reuse IDs. A new connection is NOT the old duck wearing a hat.
                        if (sameManager && _players.TryGetValue(id, out Player old) && ReferenceEquals(old.Connection, connection))
                        {
                            current.Add(id, old);
                            continue;
                        }

                        var player = new Player(connection);
                        current.Add(id, player);
                        joined.Add(player);
                    }
                }
            }

            foreach (Player player in _players.Values)
            {
                if (!current.TryGetValue(player.Id, out Player existing) || !ReferenceEquals(existing, player))
                {
                    left.Add(player);
                }
            }

            // Publish everything before firing events so plugins see the new state, not yesterday's news.
            _manager = manager;
            State = next;

            if (joined.Count != 0 || left.Count != 0)
            {
                _players = current;
                var players = new Player[current.Count];
                current.Values.CopyTo(players, 0);
                _snapshot = Array.AsReadOnly(players);
            }

            Player? host = null;
            if (next == SessionState.Host)
            {
                foreach (Player player in _snapshot)
                {
                    if (player.IsHost)
                    {
                        host = player;
                        break;
                    }
                }
            }

            if (!ReferenceEquals(_localHost, host))
            {
                _localHost = host;
                ServerEvents.RaiseLocalHostChanged(new LocalHostChangedEventArgs(host), _log);
            }

            foreach (Player player in left)
            {
                player.MarkDisconnected();
                ClearAvatar(player);
                ServerEvents.RaisePlayerLeft(new PlayerEventArgs(player), _log);
            }

            if (previous != next)
            {
                ServerEvents.RaiseSessionChanged(new SessionChangedEventArgs(previous, next), _log);
            }

            foreach (Player player in joined)
            {
                ServerEvents.RaisePlayerJoined(new PlayerEventArgs(player), _log);
            }

            foreach (Player player in _snapshot)
            {
                if (player.RefreshIdentity())
                {
                    ServerEvents.RaisePlayerIdentityChanged(new PlayerEventArgs(player), _log);
                }

                RefreshAvatar(player);
                Gameplay.Refresh(player);
            }
        }

        private static void RefreshAvatar(Player player)
        {
            Runtime.Entities.Player.NetworkPlayer? current;
            try
            {
                current = player.Entity;
            }
            catch (Exception exception)
            {
                // A busted avatar must not make the entire server disappear from our player list.
                _log($"Unable to inspect avatar for client {player.Id}: {exception.Message}");
                return;
            }

            var previous = player.ObservedAvatar;
            if (ReferenceEquals(previous, current))
            {
                return;
            }

            player.ObservedAvatar = current;
            if (!ReferenceEquals(previous, null))
            {
                Gameplay.Detach(player);
                ServerEvents.RaisePlayerDespawned(new PlayerAvatarEventArgs(player, previous!), _log);
            }

            if (current != null)
            {
                ServerEvents.RaisePlayerSpawned(new PlayerAvatarEventArgs(player, current), _log);
            }
        }

        private static void ClearAvatar(Player player)
        {
            Gameplay.Detach(player);
            var previous = player.ObservedAvatar;
            player.ObservedAvatar = null;
            if (!ReferenceEquals(previous, null))
            {
                ServerEvents.RaisePlayerDespawned(new PlayerAvatarEventArgs(player, previous!), _log);
            }
        }

        internal static void ReportError(string message)
        {
            _log(message);
        }

        private static SessionState ReadState(NetworkManager? manager)
        {
            if (manager == null || !manager.Initialized)
            {
                return SessionState.Offline;
            }

            if (manager.IsHostStarted)
            {
                return SessionState.Host;
            }

            if (manager.IsServerStarted)
            {
                return SessionState.Server;
            }

            return manager.IsClientStarted ? SessionState.Client : SessionState.Offline;
        }

        internal static bool IsCurrent(Player player)
        {
            if (Thread.CurrentThread.ManagedThreadId != _threadId || _manager == null || !IsServer)
            {
                return false;
            }

            if (!ReferenceEquals(InstanceFinder.NetworkManager, _manager) || !_manager.IsServerStarted)
            {
                return false;
            }

            var server = _manager.ServerManager;
            if (server == null || !server.Started)
            {
                return false;
            }

            return _players.TryGetValue(player.Id, out Player tracked)
                && ReferenceEquals(tracked, player)
                && server.Clients.TryGetValue(player.Id, out NetworkConnection connection)
                && ReferenceEquals(connection, player.Connection)
                && connection.IsAuthenticated
                && connection.IsActive
                && !connection.Disconnecting;
        }

        internal static bool TryKick(Player player)
        {
            // Host-only, and recheck actual authority. A cached bool is not a permission system.
            if (Thread.CurrentThread.ManagedThreadId != _threadId || !IsHost || _manager == null || !_manager.IsHostStarted)
            {
                return false;
            }

            // Wait until the local host is known. Accidentally kicking ourselves would be impressive, but no.
            if (LocalHost == null || !IsCurrent(player) || ReferenceEquals(LocalHost, player) || player.IsHost || player.Connection.IsHost || player.Connection.IsLocalClient)
            {
                return false;
            }

            // Let FishNet handle the normal disconnect. No packet shenanigans required.
            player.Connection.Disconnect(false);
            return true;
        }

        private static void Reset()
        {
            SessionState previous = State;
            IReadOnlyList<Player> old = _snapshot;
            _manager = null;
            _players.Clear();
            _snapshot = Array.AsReadOnly(Array.Empty<Player>());
            State = SessionState.Offline;
            if (_localHost != null)
            {
                _localHost = null;
                ServerEvents.RaiseLocalHostChanged(new LocalHostChangedEventArgs(null), _log);
            }

            foreach (Player player in old)
            {
                player.MarkDisconnected();
                ClearAvatar(player);
                ServerEvents.RaisePlayerLeft(new PlayerEventArgs(player), _log);
            }

            if (previous != State)
            {
                ServerEvents.RaiseSessionChanged(new SessionChangedEventArgs(previous, State), _log);
            }
        }

        internal static void Shutdown()
        {
            Reset();
            _threadId = 0;
            Moderation.ClearHistory();
        }
    }
}
