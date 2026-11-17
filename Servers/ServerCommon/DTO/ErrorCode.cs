using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CoreCommon.DTO
{
    public enum ErrorCode
    {
        NoError,
        Waiting,
        InternalError,
        ExpiredSession,
    }
}
