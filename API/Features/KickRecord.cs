using System;

namespace QuackAPI.API.Features
{
    /// <summary>Local audit record of a submitted kick, not proof of departure.</summary>
    public sealed class KickRecord
    {
        public int ClientId { get; }
        public ulong? SteamId { get; }
        public string? DisplayName { get; }
        public string Reason { get; }
        public DateTimeOffset RequestedAtUtc { get; }

        internal KickRecord(Player player, string reason)
        {
            ClientId = player.Id;
            SteamId = player.SteamId;
            DisplayName = player.DisplayName;
            Reason = reason;
            RequestedAtUtc = DateTimeOffset.UtcNow;
        }
    }
}
