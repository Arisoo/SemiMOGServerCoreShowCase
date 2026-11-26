namespace Common.DTO
{
    public enum ErrorCode
    {
        Success,
        Waiting,
        InternalError,
        ExpiredSession,
        NeedRetry,

        NotEnoughJewel,
        NotEnoughGold,
        NotEnoughStamina,
    }
}
