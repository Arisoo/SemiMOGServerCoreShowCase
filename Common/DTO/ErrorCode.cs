namespace Common.DTO
{
    public enum ErrorCode
    {
        Success,
        Waiting,
        /// <summary>
        /// 내부에러
        ///     클라이언트는 접속을 종료
        /// </summary>
        InternalError,
        /// <summary>
        /// 세션만료, 중복로그인
        ///     클라이언트는 접속을 종료
        /// </summary>
        ExpiredSession,
        /// <summary>
        /// 다시 시도 하세요
        /// </summary>
        NeedRetry,

        NotEnoughJewel,
        NotEnoughGold,
        NotEnoughStamina,

        Match_AlreadyQueued,

        Room_NotFound,
        Room_Closed,
    }
}
