namespace Common.DTO
{
    public enum ErrorCode
    {
        NoError,
        Waiting,
        InternalError,
        ExpiredSession,
        NeedRetry,
    }
}
