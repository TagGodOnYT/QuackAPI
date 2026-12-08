using QuackAPI.API.Features;
using Runtime.Entities.Player;

namespace QuackAPI.Events.EventArgs
{
    public sealed class PlayerAvatarEventArgs : System.EventArgs
    {
        public Player Player { get; }

        /// <summary>Observed avatar. On despawn it may already be destroyed; check Unity null before using it.</summary>
        public NetworkPlayer Avatar { get; }

        internal PlayerAvatarEventArgs(Player player, NetworkPlayer avatar)
        {
            Player = player;
            Avatar = avatar;
        }
    }
}
