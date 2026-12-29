using Common.DTO;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon.Exceptions
{
    public partial class CommonErrorCodeReturnExceptioin : Exception
    {
        public ErrorCode erCode { get; init; }
        
    }
}
