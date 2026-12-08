using System.Collections.Generic;

namespace QuackAPI.API.Features
{
    /// <summary>Local server's view of the lobby. Does not imply a Steam lobby or singleplayer.</summary>
    public static class Lobby
    {
        public static IReadOnlyList<Player> Players => Player.List;
        public static Player? Host => Server.LocalHost;
        public static bool CanModerate => Server.HasHostAuthority;
        public static int PlayerCount => Server.PlayerCount;

        /// <summary>Current remote connections. Empty until the host is identified.</summary>
        public static IReadOnlyList<Player> RemotePlayers
        {
            get
            {
                var result = new List<Player>();
                Player? host = Host;
                if (host == null || !Server.HasHostAuthority)
                {
                    return result.AsReadOnly();
                }

                foreach (Player player in Players)
                {
                    if (player.IsConnected && !player.IsHost && !ReferenceEquals(player, host))
                    {
                        result.Add(player);
                    }
                }

                return result.AsReadOnly();
            }
        }

        /// <summary>A host with no remote connections is not necessarily in singleplayer.</summary>
        public static bool IsEmptyOfRemotePlayers => CanModerate && RemotePlayers.Count == 0;
    }
}
