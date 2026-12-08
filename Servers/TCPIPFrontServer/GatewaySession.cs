using Server.SocketEngine;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace TCPIPFrontServer
{
    /// <summary>
    /// 이 객체가 클라이언트 연결 컨트롤러에 해당 된다.
    /// </summary>
    internal class GatewaySession : AsyncSocket
    {
        public GatewaySession(Socket socket, BufferManager bufferManager) : base(socket, bufferManager) { }


        public override void OnNewSocket()
        {
            
        }

        protected override void OnReceive(byte[] buffer, int offset, int count)
        {
            // size, type, jsongstring-with-aes-base64 단위로 어셈블/디스어셈블해서 dispatch 함

            // state에 따라 부가적인 일
            //  CheckIn 시 처음으로 보낸 sessionkey+contentskey를 멤버로 가지고 있다가, OnReceive가 발생시 일정시간마다 Redis에서 validation and inc TTL 을 수행
            //      2개의 키는 크기 때문에, 연결유지형인걸 활용 진입요청(CheckIn)에서 세션이 들고 있는다.
        }

        protected override void OnClose()
        {
            
        }
    }
}
