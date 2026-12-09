using Runtime.Entities.Item;
using Runtime.Entities.Creatures;
using Runtime.Entities.Creatures.Animals;
using Runtime.Entities.Systems.Health;

namespace QuackAPI.API.Features
{
    /// <summary>Read-only snapshot of native item state. Null values mean the handler is unavailable.</summary>
    public sealed class WorldItem
    {
        public int? ItemId { get; }
        public int? Amount { get; }
        public bool? IsPickedUp { get; }

        private WorldItem(int? itemId, int? amount, bool? pickedUp)
        {
            ItemId = itemId;
            Amount = amount;
            IsPickedUp = pickedUp;
        }

        internal static WorldItem Capture(ItemEntity item)
        {
            try
            {
                var entity = item.Entity;
                if (entity != null && entity.IsInitialized &&
                    entity.TryGetModule<IItemEntityHandler>(out var handler) && handler != null && handler.IsInitialized)
                {
                    var value = handler.ItemValue;
                    return new WorldItem(value.IsEmpty ? (int?)null : value.ItemID, value.Amount, handler.IsPickedUp);
                }
            }
            catch (System.Exception)
            {
                // Optional module data must not break the world snapshot.
            }

            return new WorldItem(null, null, null);
        }
    }

    /// <summary>Read-only snapshot of a native NetworkCreature.</summary>
    public sealed class WorldCreature
    {
        public bool? IsAnimal { get; }
        public float? Health { get; }
        public float? MaxHealth { get; }
        public bool? IsAlive { get; }

        private WorldCreature(bool? isAnimal, float? health, float? maxHealth, bool? alive)
        {
            IsAnimal = isAnimal;
            Health = health;
            MaxHealth = maxHealth;
            IsAlive = alive;
        }

        internal static WorldCreature Capture(NetworkCreature creature)
        {
            try
            {
                var entity = creature.Entity;
                if (entity != null && entity.IsInitialized)
                {
                    bool? animal = entity.TryGetModule<IAnimalMono>(out var mono) && mono != null ? true : (bool?)null;
                    if (entity.TryGetModule<IHealth>(out var health) && health != null)
                    {
                        return new WorldCreature(animal, health.CurrentHealth, health.MaxHealth, !health.IsDead);
                    }

                    return new WorldCreature(animal, null, null, null);
                }
            }
            catch (System.Exception)
            {
                // An unavailable animal module is not proof the creature is dead.
            }

            return new WorldCreature(null, null, null, null);
        }
    }
}
