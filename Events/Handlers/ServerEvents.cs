using System;
using QuackAPI.Events.EventArgs;

namespace QuackAPI.Events.Handlers
{
    /// <summary>Events are raised on the Unity game thread after a state refresh.</summary>
    public static class ServerEvents
    {
        public static event EventHandler<SessionChangedEventArgs>? SessionChanged;
        public static event EventHandler<PlayerEventArgs>? PlayerJoined;
        public static event EventHandler<PlayerEventArgs>? PlayerLeft;
        public static event EventHandler<PlayerEventArgs>? PlayerIdentityChanged;

        internal static void RaisePlayerIdentityChanged(PlayerEventArgs args, Action<string> log)
        {
            Dispatch(PlayerIdentityChanged, args, log);
        }
        public static event EventHandler<LocalHostChangedEventArgs>? LocalHostChanged;

        internal static void RaiseLocalHostChanged(LocalHostChangedEventArgs args, Action<string> log)
        {
            Dispatch(LocalHostChanged, args, log);
        }

        internal static void RaiseSessionChanged(SessionChangedEventArgs args, Action<string> log)
        {
            Dispatch(SessionChanged, args, log);
        }

        internal static void RaisePlayerJoined(PlayerEventArgs args, Action<string> log)
        {
            Dispatch(PlayerJoined, args, log);
        }

        internal static void RaisePlayerLeft(PlayerEventArgs args, Action<string> log)
        {
            Dispatch(PlayerLeft, args, log);
        }

        /// <summary>Observed when a unique server-side avatar appears. Not a pre-spawn hook.</summary>
        public static event EventHandler<PlayerAvatarEventArgs>? PlayerSpawned;

        /// <summary>Observed when an avatar disappears or is replaced. Not necessarily a death.</summary>
        public static event EventHandler<PlayerAvatarEventArgs>? PlayerDespawned;

        public static event EventHandler<KickRequestedEventArgs>? KickRequested;

        internal static void RaisePlayerSpawned(PlayerAvatarEventArgs args, Action<string> log)
        {
            Dispatch(PlayerSpawned, args, log);
        }

        internal static void RaisePlayerDespawned(PlayerAvatarEventArgs args, Action<string> log)
        {
            Dispatch(PlayerDespawned, args, log);
        }

        internal static void RaiseKickRequested(KickRequestedEventArgs args, Action<string> log)
        {
            Dispatch(KickRequested, args, log);
        }

        private static void Dispatch<T>(EventHandler<T>? handlers, T args, Action<string> log)
            where T : System.EventArgs
        {
            if (handlers == null)
            {
                return;
            }

            foreach (EventHandler<T> handler in handlers.GetInvocationList())
            {
                try
                {
                    handler(null, args);
                }
                catch (Exception exception)
                {
                    // One plugin exploding should NOT take the entire duck population with it.
                    log($"Event subscriber failed: {exception}");
                }
            }
        }
    }
}
