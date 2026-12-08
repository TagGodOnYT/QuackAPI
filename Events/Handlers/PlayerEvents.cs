using System;
using QuackAPI.API.Features;
using QuackAPI.Events.EventArgs;

namespace QuackAPI.Events.Handlers
{
    /// <summary>Native health callbacks after the game module has been discovered. Game thread only.</summary>
    public static class PlayerEvents
    {
        public static event EventHandler<PlayerHealthEventArgs>? HealthChanged;
        public static event EventHandler<PlayerHealthEventArgs>? Damaged;
        public static event EventHandler<PlayerHealthEventArgs>? Healed;
        public static event EventHandler<PlayerHealthEventArgs>? Died;
        public static event EventHandler<PlayerHealthEventArgs>? HealthReset;

        internal static void Raise(PlayerHealthEventArgs args)
        {
            EventHandler<PlayerHealthEventArgs>? handlers;
            switch (args.Kind)
            {
                case PlayerHealthEventKind.Changed: handlers = HealthChanged; break;
                case PlayerHealthEventKind.Damaged: handlers = Damaged; break;
                case PlayerHealthEventKind.Healed: handlers = Healed; break;
                case PlayerHealthEventKind.Died: handlers = Died; break;
                case PlayerHealthEventKind.Reset: handlers = HealthReset; break;
                default: return;
            }

            if (handlers == null)
            {
                return;
            }

            foreach (EventHandler<PlayerHealthEventArgs> handler in handlers.GetInvocationList())
            {
                try
                {
                    handler(null, args);
                }
                catch (Exception exception)
                {
                    Server.ReportError($"Player event subscriber failed: {exception}");
                }
            }
        }
    }
}
