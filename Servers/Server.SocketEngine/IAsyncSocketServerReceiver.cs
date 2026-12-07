using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Server.SocketEngine
{
    // ==========================================
    // 1. 이벤트 수신 인터페이스
    // ==========================================
    public interface IAsyncSocketServerReceiver
    {
        void OnNewSocket(AsyncSocket socket);
        void OnReceive(AsyncSocket socket, byte[] buffer, int offset, int count);
        void OnClose(AsyncSocket socket);
    }
}
