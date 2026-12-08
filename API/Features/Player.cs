using FishNet.Connection;

namespace QuackAPI.API.Features
{
    /// <summary>A connection tracked by the local host or server.</summary>
    public sealed class Player
    {
        internal NetworkConnection Connection { get; }

        /// <summary>Session-local ID. Never use this for persistent bans.</summary>
        public int Id { get; }

        /// <summary>Whether this was the local host when the connection was tracked.</summary>
        public bool IsHost { get; }

        /// <summary>Whether this exact connection is still active and tracked.</summary>
        public bool IsConnected => Server.IsCurrent(this);

        internal Player(NetworkConnection connection)
        {
            Connection = connection;
            Id = connection.ClientId;
            IsHost = connection.IsHost || connection.IsLocalClient;
        }

        /// <summary>Requests disconnection from the local host's session.</summary>
        /// <returns>True when the request was submitted, not when departure is confirmed.</returns>
        public bool Kick()
        {
            return Server.TryKick(this);
        }

        public override string ToString()
        {
            return $"Player {Id}";
        }
    }
}
