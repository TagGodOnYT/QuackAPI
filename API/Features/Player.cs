using System;
using System.Collections.Generic;
using FishNet.Connection;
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
            return Server.TryKick(this);
        }

        public override string ToString()
        {
            return string.IsNullOrWhiteSpace(DisplayName) ? $"Player {Id}" : $"{DisplayName} ({Id})";
        }
    }
}
