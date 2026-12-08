using System;
using System.Collections.Generic;
using System.Linq;
using QuackAPI.API.Features;

namespace QuackAPI.Plugins
{
    /// <summary>Explicit lifecycle registration for already-loaded, trusted mods. No DLL scanning.</summary>
    public static class PluginRegistry
    {
        private static readonly Dictionary<string, IQuackPlugin> Plugins = new Dictionary<string, IQuackPlugin>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<string> Order = new List<string>();
        public static bool IsReady { get; private set; }
        public static IReadOnlyList<string> Registered => Order.ToArray();

        internal static void Initialize()
        {
            IsReady = true;
        }

        public static bool Register(IQuackPlugin plugin)
        {
            if (!IsReady || !Server.IsGameThread || plugin == null || string.IsNullOrWhiteSpace(plugin.Id))
            {
                return false;
            }

            string id = plugin.Id.Trim();
            if (Plugins.ContainsKey(id))
            {
                return false;
            }

            Plugins.Add(id, plugin);
            Order.Add(id);
            try
            {
                plugin.OnEnable();
                return Plugins.ContainsKey(id);
            }
            catch (Exception exception)
            {
                Server.ReportError($"Plugin {id} failed to enable: {exception}");
                Unregister(id);
                return false;
            }
        }

        public static bool Unregister(string id)
        {
            if (!Server.IsGameThread || !Plugins.TryGetValue(id, out var plugin))
            {
                return false;
            }

            Plugins.Remove(id);
            Order.RemoveAll(value => string.Equals(value, id, StringComparison.OrdinalIgnoreCase));
            Disable(plugin, id);
            return true;
        }

        private static void Disable(IQuackPlugin plugin, string id)
        {
            try
            {
                plugin.OnDisable();
            }
            catch (Exception exception)
            {
                // One plugin can die in peace without dragging the rest of the flock with it.
                Server.ReportError($"Plugin {id} failed to disable: {exception}");
            }
        }

        internal static void Shutdown()
        {
            IsReady = false;
            foreach (var id in Order.ToArray().Reverse())
            {
                Unregister(id);
            }
        }
    }
}
