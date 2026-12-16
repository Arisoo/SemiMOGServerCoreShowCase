using Common.DTO;
using Microsoft.Extensions.Logging;
using Org.BouncyCastle.Asn1.X509;
using Server.SocketEngine;
using Server.SocketEngine.ClientSessions;
using ServerCommon.CacheMediator;
using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace TCPIPFrontServer
{
    public partial class DispatchReturnTuple
    {
        public bool preValidToken { get; set; }
        public int resPacketType {  get; set; }
        public ResponseBase response { get; set; }
    }

    public partial class QueueMatchState
    {
        public int gamemode { get; set; }
        public string ticket { get; set; }
    }
    /// <summary>
    /// 이 객체가 클라이언트 연결 컨트롤러에 해당 된다.
    ///     재사용될 부분을 Server.SocketEngine.TypedPacketSession 으로 뺀다.
    /// </summary>
    public partial class GatewayClientSession : TypedPacketSession
    {        
        public GatewayClientSession(Socket socket, BufferManager bufferManager, ILogger logger) : base(socket, bufferManager, logger) 
        {
            
        }

        public QueueMatchState? curQueueMatch;
    }
}
