using System;
using Runtime.Entities.Player.Inventory.Management;
using Runtime.Systems.Inventory.ItemContainers.Containers;

namespace QuackAPI.API.Features
{
    /// <summary>Read-only queries for an initialized player inventory. Container IDs are game-defined.</summary>
    public sealed class PlayerInventory
    {
        private readonly Player _player;
        internal PlayerInventory(Player player)
        {
            _player = player;
        }

        private PlayerInventoryManager? Resolve()
        {
            if (!_player.IsConnected)
            {
                return null;
            }

            var entity = _player.Entity?.Entity;
            if (entity == null || !entity.IsInitialized)
            {
                return null;
            }

            return entity.TryGetModule<PlayerInventoryManager>(out var inventory) ? inventory : null;
        }

        public bool IsAvailable => Resolve() != null;

        private IReadOnlyItemContainer? GetContainer(int containerId)
        {
            // A nonexistent container is not an empty container. Return null instead of lying.
            try
            {
                return Resolve()?.GetContainer(containerId);
            }
            catch (System.Collections.Generic.KeyNotFoundException)
            {
                return null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        public int? GetContainerSize(int containerId) => GetContainer(containerId)?.Size;
        public int? Count(int containerId, int itemId) => GetContainer(containerId)?.Count(itemId);
        public bool? Contains(int containerId, int itemId) => GetContainer(containerId)?.Any(itemId);
    }
}
