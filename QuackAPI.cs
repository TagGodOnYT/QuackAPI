using MelonLoader;

[assembly: MelonInfo(typeof(QuackAPI.QuackAPI), "QuackAPI", "0.1.0", "Nexa")]
[assembly: MelonGame("VampireSquid", "Quack Hunters")]

namespace QuackAPI
{
    public sealed class QuackAPI : MelonMod
    {
        public override void OnInitializeMelon()
        {
            LoggerInstance.Msg("QuackAPI initialized.");
        }

        public override void OnDeinitializeMelon()
        {
            LoggerInstance.Msg("QuackAPI shutting down.");
        }
    }
}
