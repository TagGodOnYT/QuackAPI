using System;
using System.Collections.Generic;
using System.Reflection;
using FishNet;
using FishNet.Connection;
using HarmonyLib;
using QuackAPI.API.Features;
using Runtime.Core.Lobby.Broadcasts;
using Runtime.Core.Lobby.Handlers;
using Runtime.Core.Session.Players;
using Runtime.Systems.Networked;
using Steamworks;

namespace QuackAPI.Patches
{
    internal static class IdentityHooks
    {
        private static readonly HarmonyLib.Harmony Patcher = new HarmonyLib.Harmony("QuackAPI.IdentityHooks");
        private static readonly List<LobbyPlayerIdentityService> Services = new List<LobbyPlayerIdentityService>();
        private static readonly FieldInfo? ManagerField = AccessTools.Field(typeof(BroadcasterBase), "NetworkManager");
        private static Action<string> _debug = _ => { };
        private static Action<string> _error = _ => { };
        private static string? _lastError;
        private static bool _enabled;

        internal static void Initialize(Action<string> debug, Action<string> error)
        {
            _debug = debug;
            _error = error;
            try
            {
                if (ManagerField == null)
                {
                    throw new MissingFieldException(typeof(BroadcasterBase).FullName, "NetworkManager");
                }

                // This is a plain C# service, not a MonoBehaviour. Object Search won't magically find it.
                var type = typeof(LobbyPlayerIdentityService);
                var start = AccessTools.DeclaredMethod(type, "Start", Type.EmptyTypes);
                var stop = AccessTools.DeclaredMethod(type, "Stop", Type.EmptyTypes);
                var dispose = AccessTools.DeclaredMethod(type, "Dispose", Type.EmptyTypes);
                if (start == null || stop == null || dispose == null)
                {
                    throw new MissingMethodException("Lobby identity service lifecycle changed.");
                }

                Patcher.Patch(start, postfix: new HarmonyMethod(typeof(IdentityHooks), nameof(AfterStart)));
                Patcher.Patch(stop, prefix: new HarmonyMethod(typeof(IdentityHooks), nameof(BeforeStop)));
                Patcher.Patch(dispose, prefix: new HarmonyMethod(typeof(IdentityHooks), nameof(BeforeStop)));
                _enabled = true;
                _debug("Lobby identity lifecycle hooks installed.");
            }
            catch (Exception exception)
            {
                _error($"Unable to hook lobby identity service: {exception}");
                Patcher.UnpatchSelf();
            }
        }

        private static void AfterStart(LobbyPlayerIdentityService __instance)
        {
            if (!_enabled)
            {
                return;
            }

            try
            {
                foreach (var service in Services)
                {
                    if (ReferenceEquals(service, __instance))
                    {
                        return;
                    }
                }

                __instance.DisplayNameResolved += OnDisplayNameResolved;
                Services.Add(__instance);
                _debug("Lobby identity service started.");
                Server.RequestRefresh();
            }
            catch (Exception exception)
            {
                _error($"Unable to attach lobby identity service: {exception}");
            }
        }

        private static void BeforeStop(LobbyPlayerIdentityService __instance)
        {
            try
            {
                for (int i = Services.Count - 1; i >= 0; i--)
                {
                    if (!ReferenceEquals(Services[i], __instance))
                    {
                        continue;
                    }

                    __instance.DisplayNameResolved -= OnDisplayNameResolved;
                    Services.RemoveAt(i);
                    Server.RequestRefresh();
                }
            }
            catch (Exception exception)
            {
                _error($"Unable to detach lobby identity service: {exception}");
            }
        }

        private static void OnDisplayNameResolved(NetworkConnection connection, string name)
        {
            // Let the game's identity update finish before telling plugins about it.
            Server.RequestRefresh();
        }

        internal static bool TryResolve(Player player, out ulong? steamId, out string? name)
        {
            steamId = null;
            name = null;
            if (!_enabled || !player.IsConnected)
            {
                return false;
            }

            try
            {
                LobbyPlayerIdentityService? active = null;
                var manager = InstanceFinder.NetworkManager;
                foreach (var service in Services)
                {
                    if (!ReferenceEquals(ManagerField!.GetValue(service), manager))
                    {
                        continue;
                    }

                    if (active != null)
                    {
                        return false;
                    }

                    active = service;
                }

                if (active == null || !active.IsIdentityReady(player.Connection))
                {
                    return false;
                }

                string resolved = active.GetResolvedDisplayName(PlayerId.FromConnection(player.Connection));
                name = string.IsNullOrWhiteSpace(resolved) ? null : resolved;
                if (active.GetIdentityKind(player.Connection) == EPlayerIdentity.SteamPlayer
                    && active.TryGetResolvedSteamId(player.Connection, out SteamId id)
                    && id.IsValid && id.Value != 0)
                {
                    steamId = id.Value;
                }

                // This is the game's resolved identity, not an independent Steam authentication proof.
                _lastError = null;
                return true;
            }
            catch (Exception exception)
            {
                steamId = null;
                name = null;
                if (_lastError != exception.Message)
                {
                    _lastError = exception.Message;
                    _error($"Unable to resolve player identity: {exception}");
                }

                return false;
            }
        }

        internal static void Shutdown()
        {
            _enabled = false;
            foreach (var service in Services)
            {
                service.DisplayNameResolved -= OnDisplayNameResolved;
            }

            Services.Clear();
            Patcher.UnpatchSelf();
        }
    }
}
