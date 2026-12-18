using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Server.SocketEngine.ClientSessions
{
    public abstract partial class TypedPacketSession : AsyncSocket
    {
        /// <summary>
        /// 실제 메시지 처리 구현
        ///     상속받아서 이 부분을 실제 구현
        /// </summary>
        /// <param name="type"></param>
        /// <param name="body"></param>
        /// <returns></returns>
        protected abstract Task DispatchAsync(int type, string body);

    }
}
