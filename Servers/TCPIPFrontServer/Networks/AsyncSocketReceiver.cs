using Server.SocketEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TCPIPFrontServer.Networks
{
    internal class AsyncSocketReceiver : IAsyncSocketServerReceiver
    {
        public void OnNewSocket(AsyncSocket socket)
        {

        }
        public void OnReceive(AsyncSocket socket, byte[] buffer, int offset, int count)
        {

        }
        public void OnClose(AsyncSocket socket)
        {

        }
    }
}
