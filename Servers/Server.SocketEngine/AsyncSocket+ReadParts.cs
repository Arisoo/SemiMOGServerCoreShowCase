using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace Server.SocketEngine
{
    public partial class AsyncSocket
    {
        /// <summary>
        /// AsyncSocketServer에서 호출, 따라서 호출하면 안됨
        ///     엄격하게 호출되지 않게 하려면, IAsyncReadable, IAsyncWritable 분리해야 함
        /// </summary>
        public void StartReceive()
        {
            if (0 != Volatile.Read(ref _isCloseRequested)) return;

            try
            {
                bool pending = _socket?.ReceiveAsync(_recvArgs) ?? false;
                if (!pending)
                {
                    ProcessReceive(_recvArgs);
                }
            }
            catch (Exception)
            {
                Close();
            }
        }

        private void ProcessReceive(SocketAsyncEventArgs e)
        {
            if (e.BytesTransferred > 0 && e.SocketError == SocketError.Success)
            {
                // 수신 콜백 전달
                OnReceive(e.Buffer!, e.Offset, e.BytesTransferred);

                // 반복 Receive
                StartReceive();
            }
            else
            {
                Close();
            }
        }
    }
}
