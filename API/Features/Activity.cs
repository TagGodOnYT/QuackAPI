using System;
using System.Collections.Generic;
using QuackAPI.Events.EventArgs;
using QuackAPI.Events.Handlers;

namespace QuackAPI.API.Features
{
    public sealed class ActivityRecord
    {
        public DateTimeOffset TimestampUtc { get; }
        public string Kind { get; }
        public int? ClientId { get; }
        public string Message { get; }

        internal ActivityRecord(string kind, int? clientId, string message)
        {
            TimestampUtc = DateTimeOffset.UtcNow;
            Kind = kind;
            ClientId = clientId;
            Message = message;
        }
    }

    /// <summary>Bounded in-memory history of observed API events. No live entity references or disk writes.</summary>
    public static class Activity
    {
        private const int Limit = 256;
        private static readonly Queue<ActivityRecord> History = new Queue<ActivityRecord>();
        public static IReadOnlyList<ActivityRecord> Records => Array.AsReadOnly(History.ToArray());

        public static void Clear()
        {
            if (Server.IsGameThread)
            {
                History.Clear();
            }
        }

        internal static void Initialize()
        {
            History.Clear();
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
                History.Dequeue();
            }

            History.Enqueue(new ActivityRecord(kind, id, message));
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
        private static void Health(object? sender, PlayerHealthEventArgs args) => Add(args.Kind.ToString(), args.Player.Id,
            $"{args.Player}: {args.Health:0.##}/{args.MaxHealth:0.##} HP; callback value: {args.Value}");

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
        }
    }
}
