using QuackAPI.API.Features;

namespace QuackAPI.Events.EventArgs
{
    public sealed class KickRequestedEventArgs : System.EventArgs
    {
        public Player Player { get; }
        public KickRecord Record { get; }

        internal KickRequestedEventArgs(Player player, KickRecord record)
        {
            Player = player;
            Record = record;
        }
    }
}
