using CoreCommon.DTO;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon.Exceptions
{
    public partial class SessionExpireException : Exception
    {
        public SessionExpireException() : base(ErrorCode.ExpiredSession.ToString())
        { }
    }
}
