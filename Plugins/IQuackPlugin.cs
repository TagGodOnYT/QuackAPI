namespace QuackAPI.Plugins
{
    /// <summary>Implement in a MelonLoader mod and explicitly register after QuackAPI initializes.</summary>
    public interface IQuackPlugin
    {
        string Id { get; }
        void OnEnable();
        void OnDisable();
    }
}
