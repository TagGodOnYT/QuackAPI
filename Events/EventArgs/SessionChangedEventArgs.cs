using QuackAPI.API.Enums;

namespace QuackAPI.Events.EventArgs
{
    public sealed class SessionChangedEventArgs : System.EventArgs
    {
        public SessionState Previous { get; }
        public SessionState Current { get; }

        internal SessionChangedEventArgs(SessionState previous, SessionState current)
        {
            Previous = previous;
            Current = current;
        }
    }
}
