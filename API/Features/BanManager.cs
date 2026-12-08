using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using QuackAPI.API.Enums;

namespace QuackAPI.API.Features
{
    /// <summary>Opt-in local ban list, enforced only in lobbies hosted by this game instance.</summary>
    public static class BanManager
    {
        private static Dictionary<ulong, BanRecord> _records = new Dictionary<ulong, BanRecord>();
        private static readonly Dictionary<Player, long> Attempts = new Dictionary<Player, long>();
        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        private static Func<bool> _enabled = () => false;
        private static string? _path;
        private static long _nextCheck;
        public static bool StorageReady { get; private set; }
        public static bool Enabled => StorageReady && _enabled();
        public static IReadOnlyList<BanRecord> Records => Array.AsReadOnly(_records.Values.ToArray());

        internal static void Initialize(string path, Func<bool> enabled)
        {
            _path = path;
            _enabled = enabled;
            StorageReady = false;
            _records.Clear();
            try
            {
                if (File.Exists(path))
                {
                    var lines = File.ReadAllLines(path);
                    if (lines.Length == 0 || lines[0] != "QuackAPI-Bans-v1")
                    {
                        throw new FormatException("Unknown ban file format.");
                    }

                    for (int i = 1; i < lines.Length; i++)
                    {
                        var fields = lines[i].Split('\t');
                        if (fields.Length != 4)
                        {
                            throw new FormatException($"Invalid ban row {i + 1}.");
                        }

                        ulong id = ulong.Parse(fields[0], CultureInfo.InvariantCulture);
                        if (id == 0)
                        {
                            throw new FormatException("Invalid Steam ID.");
                        }

                        var created = ParseTime(fields[1]);
                        DateTimeOffset? expires = fields[2] == "-" ? (DateTimeOffset?)null : ParseTime(fields[2]);
                        string reason = Encoding.UTF8.GetString(Convert.FromBase64String(fields[3]));
                        _records.Add(id, new BanRecord(id, reason, created, expires));
                    }
                }

                StorageReady = true;
            }
            catch (Exception exception)
            {
                // A corrupt ban file is not permission to invent a fresh one. Keep it for recovery.
                _records.Clear();
                Server.ReportError($"Ban storage unavailable; enforcement disabled: {exception.Message}");
            }
        }

        private static DateTimeOffset ParseTime(string value)
        {
            return new DateTimeOffset(long.Parse(value, CultureInfo.InvariantCulture), TimeSpan.Zero);
        }

        public static BanRecord? Get(ulong steamId)
        {
            return _records.TryGetValue(steamId, out var record) && !record.IsExpired ? record : null;
        }

        /// <summary>Save a permanent ban, or a temporary ban if duration is supplied. Enforcement is asynchronous to this call.</summary>
        public static BanResult Ban(Player? player, string reason, TimeSpan? duration = null)
        {
            if (!Server.HasHostAuthority)
            {
                return BanResult.HostAuthorityUnavailable;
            }

            if (!StorageReady)
            {
                return BanResult.StorageUnavailable;
            }

            if (!Enabled)
            {
                return BanResult.Disabled;
            }

            if (player == null || !player.IsConnected)
            {
                return BanResult.InvalidPlayer;
            }

            if (player.IsHost || ReferenceEquals(player, Server.LocalHost))
            {
                return BanResult.ProtectedHost;
            }

            if (!player.IdentityReady || !player.SteamId.HasValue || player.SteamId.Value == 0
                || Server.LocalHost?.SteamId == player.SteamId || !ReferenceEquals(Player.Get(player.SteamId.Value), player))
            {
                return BanResult.IdentityUnavailable;
            }

            var now = DateTimeOffset.UtcNow;
            if (duration.HasValue && (duration.Value <= TimeSpan.Zero || duration.Value > DateTimeOffset.MaxValue - now))
            {
                return BanResult.InvalidDuration;
            }

            var next = new Dictionary<ulong, BanRecord>(_records);
            var record = new BanRecord(player.SteamId.Value, Clean(reason), now, duration.HasValue ? now.Add(duration.Value) : (DateTimeOffset?)null);
            next[record.SteamId] = record;
            if (!Save(next))
            {
                return BanResult.StorageUnavailable;
            }

            Attempts.Remove(player);
            return BanResult.Saved;
        }

        /// <summary>Remove a local ban. Can be done offline, but never from another host's lobby.</summary>
        public static BanResult Unban(ulong steamId)
        {
            if (!Server.IsGameThread || (Server.State != SessionState.Offline && !Server.HasHostAuthority))
            {
                return BanResult.HostAuthorityUnavailable;
            }

            if (!StorageReady)
            {
                return BanResult.StorageUnavailable;
            }

            var next = new Dictionary<ulong, BanRecord>(_records);
            if (!next.Remove(steamId))
            {
                return BanResult.NotFound;
            }

            return Save(next) ? BanResult.Removed : BanResult.StorageUnavailable;
        }

        private static bool Save(Dictionary<ulong, BanRecord> next)
        {
            if (!StorageReady || _path == null)
            {
                return false;
            }

            string temporary = _path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
                var lines = new List<string> { "QuackAPI-Bans-v1" };
                foreach (var record in next.Values.OrderBy(record => record.SteamId))
                {
                    lines.Add(string.Join("\t", record.SteamId.ToString(CultureInfo.InvariantCulture),
                        record.CreatedAtUtc.UtcDateTime.Ticks.ToString(CultureInfo.InvariantCulture),
                        record.ExpiresAtUtc?.UtcDateTime.Ticks.ToString(CultureInfo.InvariantCulture) ?? "-",
                        Convert.ToBase64String(Encoding.UTF8.GetBytes(record.Reason))));
                }

                File.WriteAllLines(temporary, lines, new UTF8Encoding(false));
                // Save first, then change the live list. We do not want a Schrödinger's ban.
                if (File.Exists(_path))
                {
                    File.Replace(temporary, _path, _path + ".bak");
                }
                else
                {
                    File.Move(temporary, _path);
                }

                _records = next;
                return true;
            }
            catch (Exception exception)
            {
                Server.ReportError($"Unable to save local ban list: {exception.Message}");
                return false;
            }
        }

        internal static void Tick()
        {
            long now = Clock.ElapsedMilliseconds;
            if (now < _nextCheck)
            {
                return;
            }

            _nextCheck = now + 1000;
            if (!Enabled || !Server.HasHostAuthority)
            {
                Attempts.Clear();
                return;
            }

            try
            {
                foreach (var player in Attempts.Keys.ToArray())
                {
                    if (!player.IsConnected)
                    {
                        Attempts.Remove(player);
                    }
                }

                foreach (var player in Lobby.RemotePlayers)
                {
                    if (!player.IdentityReady || !player.SteamId.HasValue || Server.LocalHost?.SteamId == player.SteamId
                        || !ReferenceEquals(Player.Get(player.SteamId.Value), player))
                    {
                        continue;
                    }

                    var ban = Get(player.SteamId.Value);
                    if (ban == null || (Attempts.TryGetValue(player, out long previous) && now - previous < 5000))
                    {
                        continue;
                    }

                    Attempts[player] = now;
                    Moderation.Kick(player, "Banned: " + ban.Reason);
                }
            }
            catch (Exception exception)
            {
                Server.ReportError($"Ban enforcement failed: {exception.Message}");
            }
        }

        internal static void Shutdown()
        {
            Attempts.Clear();
            _records.Clear();
            StorageReady = false;
            _enabled = () => false;
        }

        private static string Clean(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                return "No reason specified.";
            }

            var chars = reason.Trim().ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (char.IsControl(chars[i]) || chars[i] == '\u2028' || chars[i] == '\u2029')
                {
                    chars[i] = ' ';
                }
            }

            return new string(chars, 0, Math.Min(chars.Length, 256));
        }
    }
}
