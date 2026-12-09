using System;
using System.Collections.Generic;
using Runtime.Entities.Player.Inventory.Management;
using Runtime.Systems.Inventory;
using Runtime.Systems.Inventory.Config;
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

        private IPlayerInventoryContainerRegistry? Resolve()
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

            // The native composition registers the manager under its interface.
            if (entity.TryGetModule<IPlayerInventoryContainerRegistry>(out var registry) && registry != null)
            {
                return registry;
            }

            return entity.TryGetModule<PlayerInventoryManager>(out var inventory) ? inventory : null;
        }

        public bool IsAvailable => Resolve() != null;

        /// <summary>Configured physical and combined container IDs, not guessed numeric ranges.</summary>
        public IReadOnlyList<int>? GetContainerIds()
        {
            var entity = _player.Entity?.Entity;
            if (entity == null || !entity.IsInitialized || !entity.TryGetModule<IPlayerInventorySetup>(out var setup) || setup == null)
            {
                return null;
            }

            var ids = new SortedSet<int>();
            if (setup.Containers != null)
            {
                foreach (var config in setup.Containers)
                {
                    if (config != null)
                    {
                        ids.Add(config.ID);
                    }
                }
            }

            if (setup.CombinedContainerDefinitions != null)
            {
                foreach (var config in setup.CombinedContainerDefinitions)
                {
                    if (config != null)
                    {
                        ids.Add(config.ID);
                    }
                }
            }

            return new List<int>(ids).AsReadOnly();
        }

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

        /// <summary>Capture the current slots in a known container. Null means unavailable.</summary>
        public IReadOnlyList<InventorySlot>? GetSlots(int containerId)
        {
            var container = GetContainer(containerId);
            if (container == null)
            {
                return null;
            }

            var result = new List<InventorySlot>();
            foreach (var reference in container.GetSlots())
            {
                if (!reference.IsValid || reference.ReadOnlySlot == null)
                {
                    continue;
                }

                var slot = reference.ReadOnlySlot;
                var value = slot.ItemValue;
                result.Add(new InventorySlot(reference.ContainerID, reference.SlotIndex,
                    slot.IsEmpty ? (int?)null : value.ItemID, slot.IsEmpty ? 0 : value.Amount));
            }

            return result.AsReadOnly();
        }

        public int? GetContainerSize(int containerId) => GetContainer(containerId)?.Size;
        public int? Count(int containerId, int itemId) => GetContainer(containerId)?.Count(itemId);
        public bool? Contains(int containerId, int itemId) => GetContainer(containerId)?.Any(itemId);
    }
}
