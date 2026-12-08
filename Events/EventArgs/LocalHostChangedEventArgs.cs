using QuackAPI.API.Features;

namespace QuackAPI.Events.EventArgs
{
    /// <summary>Raised when the local host connection becomes known or is cleared.</summary>
    public sealed class LocalHostChangedEventArgs : System.EventArgs
    {
        public Player? Player { get; }

        internal LocalHostChangedEventArgs(Player? player)
        {
            Player = player;
        }
    }
}
