using System;

namespace QuackAPI.API.Features
{
    public sealed class BanRecord
    {
        public ulong SteamId { get; }
        public string Reason { get; }
        public DateTimeOffset CreatedAtUtc { get; }
        public DateTimeOffset? ExpiresAtUtc { get; }
        public bool IsExpired => ExpiresAtUtc.HasValue && ExpiresAtUtc.Value <= DateTimeOffset.UtcNow;

        internal BanRecord(ulong steamId, string reason, DateTimeOffset createdAtUtc, DateTimeOffset? expiresAtUtc)
        {
            SteamId = steamId;
            Reason = reason;
            CreatedAtUtc = createdAtUtc;
            ExpiresAtUtc = expiresAtUtc;
        }
    }
}
