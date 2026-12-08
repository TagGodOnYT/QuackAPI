using QuackAPI.API.Features;

namespace QuackAPI.Events.EventArgs
{
    public enum PlayerHealthEventKind
    {
        Changed,
        Damaged,
        Healed,
        Died,
        Reset
    }

    public sealed class PlayerHealthEventArgs : System.EventArgs
    {
        public Player Player { get; }
        public PlayerHealthEventKind Kind { get; }
        /// <summary>The native callback's numeric argument, where supplied. Not necessarily the net HP delta.</summary>
        public float? Value { get; }
        public float Health { get; }
        public float MaxHealth { get; }

        internal PlayerHealthEventArgs(Player player, PlayerHealthEventKind kind, float? value, float health, float maxHealth)
        {
            Player = player;
            Kind = kind;
            Value = value;
            Health = health;
            MaxHealth = maxHealth;
        }
    }
}
