using System;
using System.Collections.Generic;
using System.Linq;
using QuackAPI.API.Features;

namespace QuackAPI.Commands
{
    /// <summary>A local command result for a UI or another trusted mod.</summary>
    public sealed class CommandResult
    {
        public bool Success { get; }
        public string Message { get; }

        public CommandResult(bool success, string message)
        {
            Success = success;
            Message = message ?? string.Empty;
        }
    }

    public sealed class CommandInfo
    {
        public string Name { get; }
        public string Description { get; }
        public bool HostOnly { get; }

        internal CommandInfo(string name, string description, bool hostOnly)
        {
            Name = name;
            Description = description;
            HostOnly = hostOnly;
        }
    }

    /// <summary>Local command registry. Never exposed to remote clients or network messages.</summary>
    public static class CommandRegistry
    {
        private sealed class Entry
        {
            internal readonly CommandInfo Info;
            internal readonly Func<IReadOnlyList<string>, CommandResult> Handler;

            internal Entry(CommandInfo info, Func<IReadOnlyList<string>, CommandResult> handler)
            {
                Info = info;
                Handler = handler;
            }
        }

        private static readonly Dictionary<string, Entry> Entries = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
        public static bool IsReady { get; private set; }

        public static IReadOnlyList<CommandInfo> Commands => Array.AsReadOnly(Entries.Values.Select(entry => entry.Info).OrderBy(info => info.Name).ToArray());

        internal static void Initialize()
        {
            IsReady = true;
            Register("status", "Show the current local session state.", false, args =>
                new CommandResult(true, $"Session: {Server.State}; tracked players: {Server.PlayerCount}."));
            Register("players", "List players tracked by your hosted lobby.", true, args =>
                new CommandResult(true, string.Join(Environment.NewLine, Lobby.Players.Select(player => player.ToString()))));
        }

        /// <summary>Register a command for local callers. Duplicate names are rejected.</summary>
        public static bool Register(string name, string description, bool hostOnly, Func<IReadOnlyList<string>, CommandResult> handler)
        {
            if (!IsReady || !Server.IsGameThread || string.IsNullOrWhiteSpace(name) || handler == null)
            {
                return false;
            }

            name = name.Trim();
            if (name.Any(character => !char.IsLetterOrDigit(character) && character != '-' && character != '_' && character != '.') || Entries.ContainsKey(name))
            {
                return false;
            }

            Entries.Add(name, new Entry(new CommandInfo(name, description ?? string.Empty, hostOnly), handler));
            return true;
        }

        public static bool Unregister(string name)
        {
            return IsReady && Server.IsGameThread && !string.IsNullOrWhiteSpace(name) && Entries.Remove(name.Trim());
        }

        /// <summary>Execute from the Unity game thread. Arguments are already separated by the caller.</summary>
        public static CommandResult Execute(string name, params string[] args)
        {
            if (!IsReady || !Server.IsGameThread)
            {
                return new CommandResult(false, "Commands are unavailable on this thread.");
            }

            if (string.IsNullOrWhiteSpace(name) || !Entries.TryGetValue(name.Trim(), out var entry))
            {
                return new CommandResult(false, "Unknown command.");
            }

            // A command marked host-only actually needs a host. Revolutionary stuff.
            if (entry.Info.HostOnly && !Server.HasHostAuthority)
            {
                return new CommandResult(false, "This command requires local host authority.");
            }

            try
            {
                return entry.Handler(Array.AsReadOnly((args ?? Array.Empty<string>()).ToArray()))
                    ?? new CommandResult(false, "Command returned no result.");
            }
            catch (Exception exception)
            {
                Server.ReportError($"Command {entry.Info.Name} failed: {exception}");
                return new CommandResult(false, "Command failed. See the local log.");
            }
        }

        internal static void Shutdown()
        {
            IsReady = false;
            Entries.Clear();
        }
    }
}
