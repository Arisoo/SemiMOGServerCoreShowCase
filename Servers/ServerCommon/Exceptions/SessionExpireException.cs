using Common.DTO;

namespace ServerCommon.Exceptions
{
    public partial class SessionExpireException : Exception
    {
        public SessionExpireException() : base(ErrorCode.ExpiredSession.ToString())
        { }
    }
}
