using MelonLoader;
using QuackAPI.API.Features;

[assembly: MelonInfo(typeof(QuackAPI.Bootstrap), "QuackAPI", "0.1.0", "Nexa")]
[assembly: MelonGame("VampireSquid", "Quack Hunters")]

namespace QuackAPI
{
    public sealed class Bootstrap : MelonMod
    {
        public override void OnInitializeMelon()
        {
            Server.Initialize(message => LoggerInstance.Error(message));
            LoggerInstance.Msg("QuackAPI initialized.");
        }

        public override void OnUpdate()
        {
            Server.Tick();
        }

        public override void OnDeinitializeMelon()
        {
            Server.Shutdown();
            LoggerInstance.Msg("QuackAPI shutting down.");
        }
    }
}
