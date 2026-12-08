using System;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Managing.Client;
using FishNet.Managing.Server;
using FishNet.Transporting;
using HarmonyLib;
using QuackAPI.API.Features;

namespace QuackAPI.Patches
{
    internal static class NetworkHooks
    {
        private static readonly HarmonyLib.Harmony Patcher = new HarmonyLib.Harmony("QuackAPI.NetworkHooks");
        private static NetworkManager? _manager;
        private static ServerManager? _server;
        private static ClientManager? _client;
        private static Action<string> _log = _ => { };
        private static Action<string> _error = _ => { };
        private static bool _enabled;
        private static bool _observed;

        internal static void Initialize(Action<string> log, Action<string> error)
        {
            _log = log;
            _error = error;
            _enabled = true;

            try
            {
                // We only need to patch initialization. FishNet already gives us the actual events.
                var target = AccessTools.Method(typeof(NetworkManager), "Awake", Type.EmptyTypes);
                if (target == null)
                {
                    throw new MissingMethodException(typeof(NetworkManager).FullName, "Awake");
                }

                Patcher.Patch(target, postfix: new HarmonyMethod(typeof(NetworkHooks), nameof(AfterAwake)));
                _log("NetworkManager.Awake hook installed.");
            }
            catch (Exception exception)
            {
                // PRAY this is NEVER TRUE. Keep the fallback alive if Harmony has a bad day.
                _error($"Network initialization hook failed: {exception}");
            }
        }

        private static void AfterAwake(NetworkManager __instance)
        {
            if (!_enabled)
            {
                return;
            }

            try
            {
                _log($"NetworkManager.Awake: {__instance.name}, initialized={__instance.Initialized}");
                Observe(__instance);
                Server.RequestRefresh();
            }
            catch (Exception exception)
            {
                _error($"NetworkManager.Awake callback failed: {exception}");
            }
        }

        internal static void Observe(NetworkManager? manager)
        {
            if (!_enabled)
            {
                return;
            }

            if (manager == null || !manager.Initialized)
            {
                if (!_observed || _manager != null)
                {
                    _log(manager == null ? "Waiting for a FishNet NetworkManager." : "FishNet NetworkManager is not initialized yet.");
                    _observed = true;
                }

                Detach();
                return;
            }

            if (ReferenceEquals(_manager, manager) && ReferenceEquals(_server, manager.ServerManager) && ReferenceEquals(_client, manager.ClientManager))
            {
                return;
            }

            // A scene change can replace the manager. Nobody wants duplicate event registrations.
            Detach();
            _manager = manager;
            _server = manager.ServerManager;
            _client = manager.ClientManager;
            _observed = true;

            if (_server != null)
            {
                _server.OnServerConnectionState += OnServerState;
                _server.OnRemoteConnectionState += OnRemoteState;
                _server.OnAuthenticationResult += OnAuthentication;
            }

            if (_client != null)
            {
                _client.OnClientConnectionState += OnClientState;
            }

            _log($"FishNet callbacks registered: {manager.name} (server={manager.IsServerStarted}, client={manager.IsClientStarted})");
        }

        private static void OnServerState(ServerConnectionStateArgs args)
        {
            _log($"FishNet server state: {args.ConnectionState}");
            Server.RequestRefresh();
        }

        private static void OnClientState(ClientConnectionStateArgs args)
        {
            _log($"FishNet client state: {args.ConnectionState}");
            Server.RequestRefresh();
        }

        private static void OnRemoteState(NetworkConnection connection, RemoteConnectionStateArgs args)
        {
            _log($"FishNet remote connection: {connection.ClientId}, {args.ConnectionState}");
            Server.RequestRefresh();
        }

        private static void OnAuthentication(NetworkConnection connection, bool authenticated)
        {
            _log($"FishNet authentication: {connection.ClientId}, success={authenticated}");
            // Wait until the next update so FishNet can finish changing the connection.
            Server.RequestRefresh();
        }

        private static void Detach()
        {
            if (!ReferenceEquals(_server, null))
            {
                _server.OnServerConnectionState -= OnServerState;
                _server.OnRemoteConnectionState -= OnRemoteState;
                _server.OnAuthenticationResult -= OnAuthentication;
            }

            if (!ReferenceEquals(_client, null))
            {
                _client.OnClientConnectionState -= OnClientState;
            }

            _manager = null;
            _server = null;
            _client = null;
        }

        internal static void Shutdown()
        {
            _enabled = false;
            Detach();
            Patcher.UnpatchSelf();
            _observed = false;
        }
    }
}
