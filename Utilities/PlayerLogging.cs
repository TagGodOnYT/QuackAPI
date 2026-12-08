using System;
using System.Collections.Generic;
using System.Diagnostics;
using QuackAPI.API.Features;

namespace QuackAPI.Utilities
{
    internal sealed class PlayerLogging
    {
        private sealed class Entry
        {
            internal long JoinedAt;
            internal long LastIdentityChange;
            internal bool Announced;
            internal string? LastName;
        }

        private const long NameSettleMs = 2000;
        private const long MaximumWaitMs = 5000;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly Dictionary<Player, Entry> _entries = new Dictionary<Player, Entry>();
        private readonly Action<string> _log;
        private readonly Action<string> _debug;

        internal PlayerLogging(Action<string> log, Action<string> debug)
        {
            _log = log;
            _debug = debug;
        }

        internal void Joined(Player player)
        {
            if (_entries.ContainsKey(player))
            {
                return;
            }

            long now = _clock.ElapsedMilliseconds;
            _entries.Add(player, new Entry
            {
                JoinedAt = now,
                LastIdentityChange = now
            });
            _debug($"Client {player.Id} connected; waiting for lobby identity.");
        }

        internal void IdentityChanged(Player player)
        {
            if (!_entries.TryGetValue(player, out Entry entry))
            {
                return;
            }

            entry.LastIdentityChange = _clock.ElapsedMilliseconds;
            if (player.IdentityReady)
            {
                entry.LastName = CleanName(player.DisplayName) ?? entry.LastName;
            }

            _debug($"Client {player.Id} identity updated: {Format(player, entry)}; ready={player.IdentityReady}; Steam ID={player.SteamId?.ToString() ?? "unresolved"}");
        }

        internal void Tick()
        {
            long now = _clock.ElapsedMilliseconds;
            foreach (var pair in _entries)
            {
                Player player = pair.Key;
                Entry entry = pair.Value;
                if (entry.Announced)
                {
                    continue;
                }

                // Steam takes its sweet time naming our ducks. Give it a moment, not an eternity.
                bool settled = player.IdentityReady && entry.LastName != null
                    && now - entry.LastIdentityChange >= NameSettleMs;
                if (settled || now - entry.JoinedAt >= MaximumWaitMs)
                {
                    Announce(player, entry);
                }
            }
        }

        internal void Left(Player player)
        {
            if (!_entries.TryGetValue(player, out Entry entry))
            {
                return;
            }

            // Even a player who leaves before their name loads deserves a matching join/leave log.
            Announce(player, entry);
            _log($"{Format(player, entry)} has left the game.");
            _entries.Remove(player);
        }

        private void Announce(Player player, Entry entry)
        {
            if (entry.Announced)
            {
                return;
            }

            entry.Announced = true;
            _log($"{Format(player, entry)} has joined the game.");
        }

        private static string Format(Player player, Entry entry)
        {
            string name = entry.LastName ?? "Unknown player";
            return $"{name} (Client ID: {player.Id})";
        }

        private static string? CleanName(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            // Usernames do not get to forge extra lines in the server console.
            var chars = name!.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (char.IsControl(chars[i]) || chars[i] == '\u2028' || chars[i] == '\u2029')
                {
                    chars[i] = ' ';
                }
            }

            return new string(chars);
        }
    }
}
