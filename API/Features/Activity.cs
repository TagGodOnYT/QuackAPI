using System;
using System.Collections.Generic;
using System.Linq;
using QuackAPI.Events.EventArgs;
using QuackAPI.Events.Handlers;

namespace QuackAPI.API.Features
{
    public sealed class ActivityRecord
    {
        public DateTimeOffset TimestampUtc { get; }
        public DateTimeOffset FirstTimestampUtc { get; }
        public int Count { get; }
        public double? CallbackTotal { get; }
        public string Kind { get; }
        public int? ClientId { get; }
        public string Message { get; }

        internal ActivityRecord(string kind, int? clientId, string message, DateTimeOffset? first = null, int count = 1, double? callbackTotal = null)
        {
            TimestampUtc = DateTimeOffset.UtcNow;
            FirstTimestampUtc = first ?? TimestampUtc;
            Count = count;
            CallbackTotal = callbackTotal;
            Kind = kind;
            ClientId = clientId;
            Message = message;
        }
    }

    /// <summary>Bounded in-memory history of observed API events. No live entity references or disk writes.</summary>
    public static class Activity
    {
        private const int Limit = 256;
        private static readonly LinkedList<ActivityRecord> History = new LinkedList<ActivityRecord>();
        private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
        private static long _lastHealTime;
        private static WeakReference<Player>? _lastHealPlayer;
        public static IReadOnlyList<ActivityRecord> Records => Query();

        public static void Clear()
        {
            if (Server.IsGameThread)
            {
                History.Clear();
                _lastHealPlayer = null;
            }
        }

        internal static void Initialize()
        {
            History.Clear();
            _lastHealPlayer = null;
            ServerEvents.SessionChanged += SessionChanged;
            ServerEvents.PlayerJoined += Joined;
            ServerEvents.PlayerLeft += Left;
            ServerEvents.PlayerIdentityChanged += IdentityChanged;
            ServerEvents.PlayerSpawned += Spawned;
            ServerEvents.PlayerDespawned += Despawned;
            ServerEvents.KickRequested += Kick;
            PlayerEvents.Damaged += Health;
            PlayerEvents.Healed += Health;
            PlayerEvents.Died += Health;
            PlayerEvents.HealthReset += Health;
        }

        private static void Add(string kind, int? id, string message)
        {
            if (!Server.IsGameThread)
            {
                return;
            }

            // Keep a useful history, not a full autobiography of every duck.
            while (History.Count >= Limit)
            {
                History.RemoveFirst();
            }

            History.AddLast(new ActivityRecord(kind, id, message));
            _lastHealPlayer = null;
        }

        private static void SessionChanged(object? sender, SessionChangedEventArgs args)
        {
            Add("Session", null, $"{args.Previous} -> {args.Current}");
        }

        private static void Joined(object? sender, PlayerEventArgs args) => Add("Joined", args.Player.Id, args.Player.ToString());
        private static void Left(object? sender, PlayerEventArgs args) => Add("Left", args.Player.Id, args.Player.ToString());
        private static void IdentityChanged(object? sender, PlayerEventArgs args) => Add("Identity", args.Player.Id, args.Player.ToString());
        private static void Spawned(object? sender, PlayerAvatarEventArgs args) => Add("Spawned", args.Player.Id, args.Player.ToString());
        private static void Despawned(object? sender, PlayerAvatarEventArgs args) => Add("Despawned", args.Player.Id, args.Player.ToString());
        private static void Kick(object? sender, KickRequestedEventArgs args) => Add("Kick requested", args.Record.ClientId, args.Record.Reason);
        private static void Health(object? sender, PlayerHealthEventArgs args)
        {
            if (!Server.IsGameThread)
            {
                return;
            }

            if (args.Kind != PlayerHealthEventKind.Healed || !args.Value.HasValue)
            {
                Add(args.Kind.ToString(), args.Player.Id, $"{args.Player}: {args.Health:0.##}/{args.MaxHealth:0.##} HP; callback value: {args.Value}");
                return;
            }

            long now = Clock.ElapsedMilliseconds;
            var previous = History.Last?.Value;
            bool merge = previous != null && previous.Kind == "Healed" && previous.CallbackTotal.HasValue &&
                _lastHealPlayer != null && _lastHealPlayer.TryGetTarget(out var player) && ReferenceEquals(player, args.Player) &&
                now - _lastHealTime <= 2000 && previous.Count < int.MaxValue;
            int count = merge ? previous!.Count + 1 : 1;
            double total = (merge ? previous!.CallbackTotal!.Value : 0d) + args.Value.Value;
            var record = new ActivityRecord("Healed", args.Player.Id,
                $"{args.Player}: {args.Health:0.##}/{args.MaxHealth:0.##} HP; callback total: {total:0.##}",
                merge ? previous!.FirstTimestampUtc : (DateTimeOffset?)null, count, total);

            if (merge)
            {
                History.Last!.Value = record;
            }
            else
            {
                if (History.Count >= Limit)
                {
                    History.RemoveFirst();
                }

                History.AddLast(record);
            }

            _lastHealTime = now;
            _lastHealPlayer = new WeakReference<Player>(args.Player);
        }

        /// <summary>Filter the bounded history by exact event kind or session-local client ID.</summary>
        public static IReadOnlyList<ActivityRecord> Query(string? kind = null, int? clientId = null)
        {
            if (!Server.IsGameThread)
            {
                return Array.AsReadOnly(Array.Empty<ActivityRecord>());
            }

            return Array.AsReadOnly(History.Where(record =>
                (string.IsNullOrWhiteSpace(kind) || string.Equals(record.Kind, kind, StringComparison.OrdinalIgnoreCase)) &&
                (!clientId.HasValue || record.ClientId == clientId)).ToArray());
        }

        internal static void Shutdown()
        {
            ServerEvents.SessionChanged -= SessionChanged;
            ServerEvents.PlayerJoined -= Joined;
            ServerEvents.PlayerLeft -= Left;
            ServerEvents.PlayerIdentityChanged -= IdentityChanged;
            ServerEvents.PlayerSpawned -= Spawned;
            ServerEvents.PlayerDespawned -= Despawned;
            ServerEvents.KickRequested -= Kick;
            PlayerEvents.Damaged -= Health;
            PlayerEvents.Healed -= Health;
            PlayerEvents.Died -= Health;
            PlayerEvents.HealthReset -= Health;
            History.Clear();
            _lastHealPlayer = null;
        }
    }
}
