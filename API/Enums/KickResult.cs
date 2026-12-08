namespace QuackAPI.API.Enums
{
    public enum KickResult
    {
        Requested,
        NotOnGameThread,
        HostAuthorityUnavailable,
        InvalidPlayer,
        ProtectedHost,
        Rejected,
        Failed
    }
}
