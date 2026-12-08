using Server.SocketEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TCPIPFrontServer
{
    internal partial class GatewaySession : AsyncSocket
    {
        private void Dispatch(int type, string body)
        {
            // body decode는 여기서 한다.
            // modern switch sample
            //// 단 1줄씩 매핑되므로 Git 충돌 가능성 극소화
            //object? msg = type switch
            //{
            //    101 => new CheckIn(body),
            //    102 => new Heartbeat(body),
            //    201 => new RequestMatch(body),
            //    202 => new CancelMatch(body),
            //    _ => null
            //};

            //if (msg != null) HandleMessage(msg);
        }
    }
}
