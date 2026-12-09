namespace QuackAPI.API.Features
{
    public sealed class InventorySlot
    {
        public int ContainerId { get; }
        public int Index { get; }
        public int? ItemId { get; }
        public int Amount { get; }
        public bool IsEmpty => !ItemId.HasValue;

        internal InventorySlot(int containerId, int index, int? itemId, int amount)
        {
            ContainerId = containerId;
            Index = index;
            ItemId = itemId;
            Amount = amount;
        }
    }
}
