using System;
using QuackAPI.API.Features;

namespace QuackAPI.Events.EventArgs
{
    public sealed class PlayerEventArgs : System.EventArgs
    {
        public Player Player { get; }

        internal PlayerEventArgs(Player player)
        {
            Player = player;
        }
    }
}
