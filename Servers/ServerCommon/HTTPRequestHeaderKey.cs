using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon
{
    public static partial class HTTPRequestHeaderKey
    {
        public const string ALB_IP_Forward = "X-Forwarded-For";
        public const string LoginToken = "LoginToken";
        public const string ContentsTicket = "ContentsTicket";
    }
}
