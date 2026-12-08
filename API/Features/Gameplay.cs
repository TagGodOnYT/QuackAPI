using System;
using System.Collections.Generic;
using Runtime.Entities.Player.Health;
using Runtime.Entities.Systems.Health;
using QuackAPI.Events.EventArgs;
using QuackAPI.Events.Handlers;

namespace QuackAPI.API.Features
{
    internal static class Gameplay
    {
        private static readonly Dictionary<Player, HealthSubscription> Subscriptions = new Dictionary<Player, HealthSubscription>();

        internal static IHealth? GetHealth(Player player)
        {
            if (!player.IsConnected)
            {
                return null;
            }

            var entity = player.Entity?.Entity;
            if (entity == null || !entity.IsInitialized)
            {
                return null;
            }

            // Modules can be registered under interfaces rather than the concrete class. Unity loves options.
            if (entity.TryGetModule<IPlayerHealth>(out var playerHealth) && playerHealth is IHealth typed)
            {
                return typed;
            }

            if (entity.TryGetModule<IHealth>(out var health))
            {
                return health;
            }

            if (entity.TryGetModule<PlayerHealth>(out var concrete))
            {
                return concrete;
            }

            return null;
        }

        internal static void Refresh(Player player)
        {
            try
            {
                var health = GetHealth(player);
                if (Subscriptions.TryGetValue(player, out var old))
                {
                    if (ReferenceEquals(old.Health, health))
                    {
                        return;
                    }

                    Detach(player);
                }

                if (health != null)
                {
                    Subscriptions.Add(player, new HealthSubscription(player, health));
                }
            }
            catch (Exception exception)
            {
                // A health module having a bad day should not disconnect the entire lobby.
                if (Reported.Add(player))
                {
                    Server.ReportError($"Health module unavailable for client {player.Id}: {exception}");
                }
            }
        }

        private static readonly HashSet<Player> Reported = new HashSet<Player>();

        internal static void Detach(Player player)
        {
            Reported.Remove(player);
            if (Subscriptions.TryGetValue(player, out var old))
            {
                Subscriptions.Remove(player);
                old.Dispose();
            }
        }

        internal static void Shutdown()
        {
            foreach (var entry in Subscriptions.Values)
            {
                entry.Dispose();
            }

            Subscriptions.Clear();
            Reported.Clear();
        }

        private sealed class HealthSubscription : IDisposable
        {
            internal IHealth Health { get; }
            private readonly Player _player;
            private bool _disposed;

            internal HealthSubscription(Player player, IHealth health)
            {
                _player = player;
                Health = health;
                Health.Changed += Changed;
                Health.Damaged += Damaged;
                Health.Healed += Healed;
                Health.Dead += Dead;
                Health.Reset += Reset;
            }

            private bool IsCurrent => !_disposed && Server.IsGameThread && _player.IsConnected;
            private void Changed(float value) => Raise(PlayerHealthEventKind.Changed, value);
            private void Damaged(float value) => Raise(PlayerHealthEventKind.Damaged, value);
            private void Healed(float value) => Raise(PlayerHealthEventKind.Healed, value);
            private void Dead() => Raise(PlayerHealthEventKind.Died, null);
            private void Reset() => Raise(PlayerHealthEventKind.Reset, null);

            private void Raise(PlayerHealthEventKind kind, float? value)
            {
                try
                {
                    if (IsCurrent && ReferenceEquals(GetHealth(_player), Health))
                    {
                        PlayerEvents.Raise(new PlayerHealthEventArgs(_player, kind, value, Health.CurrentHealth, Health.MaxHealth));
                    }
                }
                catch (Exception exception)
                {
                    Server.ReportError($"Health event failed for client {_player.Id}: {exception.Message}");
                }
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                Health.Changed -= Changed;
                Health.Damaged -= Damaged;
                Health.Healed -= Healed;
                Health.Dead -= Dead;
                Health.Reset -= Reset;
            }
        }
    }
}
