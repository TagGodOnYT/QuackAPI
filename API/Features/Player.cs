using System;
using System.Collections.Generic;
using System.Diagnostics;
using FishNet.Connection;
using QuackAPI.API.Enums;
using QuackAPI.Patches;
using Runtime.Entities.Player;
using UnityEngine;

namespace QuackAPI.API.Features
{
    /// <summary>A connection tracked by the local host or server. Use on the Unity game thread.</summary>
    public sealed class Player
    {
        internal NetworkConnection Connection { get; }

        /// <summary>Session-local ID. Never use this for persistent bans.</summary>
        public int Id { get; }

        private readonly Stopwatch _connectionClock = Stopwatch.StartNew();

        /// <summary>Time when QuackAPI first observed this authenticated connection.</summary>
        public DateTimeOffset ConnectedAtUtc { get; } = DateTimeOffset.UtcNow;

        /// <summary>Observed connection duration, frozen when the player leaves.</summary>
        public TimeSpan ConnectedDuration => _connectionClock.Elapsed;
        public DateTimeOffset? DisconnectedAtUtc { get; private set; }
        public bool HasAvatar => Entity != null;

        /// <summary>Null until the game has initialized this player's health module.</summary>
        public float? Health => Gameplay.GetHealth(this)?.CurrentHealth;
        public float? MaxHealth => Gameplay.GetHealth(this)?.MaxHealth;
        public bool? IsAlive
        {
            get
            {
                var health = Gameplay.GetHealth(this);
                return health == null ? (bool?)null : !health.IsDead;
            }
        }

        public PlayerInventory Inventory => new PlayerInventory(this);

        internal NetworkPlayer? ObservedAvatar { get; set; }

        internal void MarkDisconnected()
        {
            if (!DisconnectedAtUtc.HasValue)
            {
                DisconnectedAtUtc = DateTimeOffset.UtcNow;
                _connectionClock.Stop();
            }
        }

        /// <summary>Last identity reported by the game. Null until Steam identity resolves, or for LAN players.</summary>
        public ulong? SteamId { get; private set; }

        /// <summary>Last resolved lobby name, or null if the game has not supplied one.</summary>
        public string? DisplayName { get; private set; }

        public bool IdentityReady { get; private set; }
        public bool IsHost => IsConnected && Server.IsHost && (Connection.IsHost || Connection.IsLocalClient);
        public bool IsConnected => Server.IsCurrent(this);
        public static IReadOnlyList<Player> List => Server.Players;

        /// <summary>The actual spawned player component, not just the first object the client owns.</summary>
        public NetworkPlayer? Entity
        {
            get
            {
                if (!IsConnected)
                {
                    return null;
                }

                NetworkPlayer? result = null;
                foreach (var networkObject in Connection.Objects)
                {
                    if (networkObject == null || !networkObject.IsSpawned || !networkObject.IsServerInitialized)
                    {
                        continue;
                    }

                    foreach (var behaviour in networkObject.NetworkBehaviours)
                    {
                        if (!(behaviour is NetworkPlayer candidate) || candidate == null || candidate.IsBot
                            || !candidate.IsServerInitialized || !ReferenceEquals(candidate.Owner, Connection)
                            || candidate.Id.Value != Id)
                        {
                            continue;
                        }

                        // Two avatars for one connection? PRAY this is a respawn, not duck mitosis.
                        if (result != null && !ReferenceEquals(result, candidate))
                        {
                            return null;
                        }

                        result = candidate;
                    }
                }

                return result;
            }
        }

        public GameObject? GameObject => Entity?.gameObject;

        /// <summary>Null when the player has no spawned avatar. Read-only for now.</summary>
        public Vector3? Position => Entity?.transform.position;

        /// <summary>Null when the player has no spawned avatar. Read-only for now.</summary>
        public Quaternion? Rotation => Entity?.transform.rotation;

        internal Player(NetworkConnection connection)
        {
            Connection = connection;
            Id = connection.ClientId;
        }

        internal bool RefreshIdentity()
        {
            bool ready = IdentityHooks.TryResolve(this, out ulong? steamId, out string? name);
            if (IdentityReady == ready && SteamId == steamId && DisplayName == name)
            {
                return false;
            }

            IdentityReady = ready;
            SteamId = steamId;
            DisplayName = name;
            return true;
        }

        public static Player? Get(int clientId)
        {
            Player? player = Server.GetPlayer(clientId);
            return player != null && player.IsConnected ? player : null;
        }

        public static Player? Get(ulong steamId)
        {
            if (steamId == 0)
            {
                return null;
            }

            return FindUnique(player => player.IdentityReady && player.SteamId == steamId);
        }

        /// <summary>Exact, case-insensitive name match. Returns null if multiple players match.</summary>
        public static Player? Get(string displayName)
        {
            if (string.IsNullOrWhiteSpace(displayName))
            {
                return null;
            }

            return FindUnique(player => player.IdentityReady &&
                string.Equals(player.DisplayName, displayName, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Find the tracked owner of this exact avatar.</summary>
        public static Player? Get(NetworkPlayer entity)
        {
            if (entity == null)
            {
                return null;
            }

            return FindUnique(player => ReferenceEquals(player.Entity, entity));
        }

        /// <summary>Find all connected players whose name contains the query. Never use a fuzzy match for a ban.</summary>
        public static IReadOnlyList<Player> Find(string query)
        {
            var result = new List<Player>();
            if (string.IsNullOrWhiteSpace(query))
            {
                return result.AsReadOnly();
            }

            foreach (Player player in List)
            {
                if (player.IsConnected && player.IdentityReady && player.DisplayName != null
                    && player.DisplayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    result.Add(player);
                }
            }

            return result.AsReadOnly();
        }

        private static Player? FindUnique(Func<Player, bool> matches)
        {
            Player? result = null;
            foreach (Player player in List)
            {
                if (!player.IsConnected || !matches(player))
                {
                    continue;
                }

                // Never silently pick the wrong duck just because two people have the same name.
                if (result != null)
                {
                    return null;
                }

                result = player;
            }

            return result;
        }

        /// <summary>Requests disconnection from the local host's session.</summary>
        /// <returns>True when the request was submitted, not when departure is confirmed.</returns>
        public bool Kick()
        {
            return Kick("No reason specified.");
        }

        /// <summary>Request a kick and record a host-local moderation reason.</summary>
        public bool Kick(string reason)
        {
            return Moderation.Kick(this, reason) == KickResult.Requested;
        }

        public override string ToString()
        {
            return string.IsNullOrWhiteSpace(DisplayName) ? $"Player {Id}" : $"{DisplayName} ({Id})";
        }
    }
}
