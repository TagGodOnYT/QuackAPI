using System;
using System.Collections.Generic;
using Infernalis.Runtime.Composition.Context;
using Runtime.Systems.Items;
using Runtime.Systems.Inventory.Core;

namespace QuackAPI.API.Features
{
    /// <summary>Immutable item definition from the game's loaded configuration catalog, not an item instance.</summary>
    public sealed class Item
    {
        public int Id { get; }
        public string AssetName { get; }
        public string Name { get; }
        public string? Description { get; }
        public int MaxStackSize { get; }
        public ItemFlags Flags { get; }
        /// <summary>Native flags, not an inferred weapon/food classification.</summary>
        public string Category => Flags.ToString();
        public bool HasLocalizedName { get; }

        private Item(ItemConfig config)
        {
            Id = config.ID;
            AssetName = config.name;
            MaxStackSize = config.MaxAmountInSlot;
            Flags = config.Flags;
            string? localizedName = ReadLocalized(() => config.LocalizedName);
            HasLocalizedName = !string.IsNullOrWhiteSpace(localizedName);
            Name = HasLocalizedName ? localizedName! : AssetName;
            if (string.IsNullOrWhiteSpace(Name))
            {
                Name = $"Item {Id}";
            }

            Description = ReadLocalized(() => config.LocalizedDescription);
        }

        private static string? ReadLocalized(Func<string> getter)
        {
            try
            {
                var value = getter();
                return string.IsNullOrWhiteSpace(value) ? null : value;
            }
            catch (Exception)
            {
                // Localization isn't guaranteed to be ready when configs become available.
                return null;
            }
        }

        private static ItemConfigProvider? Resolve()
        {
            if (!Server.IsGameThread)
            {
                return null;
            }

            return GlobalContext.TryGet<ItemConfigProvider>(out var provider) && provider != null
                ? provider : null;
        }

        public static bool IsAvailable => Resolve()?.ConfigsList != null;

        /// <summary>Capture configured items on the game thread. May resolve localized strings; do not call every frame.</summary>
        public static IReadOnlyList<Item> List => Snapshot();

        public static IReadOnlyList<Item> Snapshot()
        {
            var provider = Resolve();
            var result = new List<Item>();
            var configs = provider?.ConfigsList;
            if (configs == null)
            {
                return result.AsReadOnly();
            }

            // Do not silently assign an ambiguous ID to an arbitrary item.
            var counts = new Dictionary<int, int>();
            foreach (var config in configs)
            {
                if (config == null)
                {
                    continue;
                }

                counts.TryGetValue(config.ID, out int count);
                counts[config.ID] = count + 1;
            }

            foreach (var config in configs)
            {
                if (config != null && counts[config.ID] == 1)
                {
                    result.Add(new Item(config));
                }
            }

            result.Sort((left, right) =>
            {
                int order = StringComparer.OrdinalIgnoreCase.Compare(left.Name, right.Name);
                return order == 0 ? left.Id.CompareTo(right.Id) : order;
            });
            return result.AsReadOnly();
        }

        /// <summary>Resolve a unique configured ID; null if unavailable, unknown or ambiguous.</summary>
        public static Item? Get(int id)
        {
            var configs = Resolve()?.ConfigsList;
            if (configs == null)
            {
                return null;
            }

            ItemConfig? match = null;
            foreach (var config in configs)
            {
                if (config == null || config.ID != id)
                {
                    continue;
                }

                if (match != null)
                {
                    return null;
                }

                match = config;
            }

            return match == null ? null : new Item(match);
        }

        /// <summary>Case-insensitive partial search of name, asset name or exact numeric ID.</summary>
        public static IReadOnlyList<Item> Find(string query)
        {
            var result = new List<Item>();
            if (string.IsNullOrWhiteSpace(query))
            {
                return result.AsReadOnly();
            }

            query = query.Trim();
            foreach (var item in Snapshot())
            {
                if (item.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    item.AssetName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    item.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) == query)
                {
                    result.Add(item);
                }
            }

            return result.AsReadOnly();
        }
    }
}
