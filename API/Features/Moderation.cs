using System;
using System.Collections.Generic;
using QuackAPI.API.Enums;
using QuackAPI.Events.EventArgs;
using QuackAPI.Events.Handlers;

namespace QuackAPI.API.Features
{
    /// <summary>Host-local moderation actions. Call on the Unity game thread.</summary>
    public static class Moderation
    {
        private const int HistoryLimit = 128;
        private static readonly Queue<KickRecord> History = new Queue<KickRecord>();

        /// <summary>Recent submitted kicks in this game process, oldest first. Not saved to disk.</summary>
        public static IReadOnlyList<KickRecord> KickHistory => Array.AsReadOnly(History.ToArray());

        /// <summary>Checks current host authority and requests a normal disconnect.</summary>
        /// <remarks>The reason is recorded locally, not sent to the client by FishNet.</remarks>
        public static KickResult Kick(Player? player, string reason = "No reason specified.")
        {
            if (!Server.IsGameThread)
            {
                return KickResult.NotOnGameThread;
            }

            if (!Server.HasHostAuthority)
            {
                return KickResult.HostAuthorityUnavailable;
            }

            if (player == null || !player.IsConnected)
            {
                return KickResult.InvalidPlayer;
            }

            if (player.IsHost || ReferenceEquals(player, Server.LocalHost))
            {
                return KickResult.ProtectedHost;
            }

            var record = new KickRecord(player, CleanReason(reason));
            try
            {
                if (!Server.TryKick(player))
                {
                    return KickResult.Rejected;
                }
            }
            catch (Exception exception)
            {
                Server.ReportError($"Kick request failed for client {player.Id}: {exception}");
                return KickResult.Failed;
            }

            // Keep a little paperwork, not the entire history of duck civilization.
            while (History.Count >= HistoryLimit)
            {
                History.Dequeue();
            }

            History.Enqueue(record);
            ServerEvents.RaiseKickRequested(new KickRequestedEventArgs(player, record), Server.ReportError);
            return KickResult.Requested;
        }

        internal static void ClearHistory()
        {
            History.Clear();
        }

        private static string CleanReason(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                return "No reason specified.";
            }

            string trimmed = reason.Trim();
            var chars = trimmed.Substring(0, Math.Min(trimmed.Length, 256)).ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (char.IsControl(chars[i]) || chars[i] == '\u2028' || chars[i] == '\u2029')
                {
                    chars[i] = ' ';
                }
            }

            return new string(chars);
        }
    }
}
