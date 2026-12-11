using MemoryPack;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.Sockets;

// c/c++ struct memcpy 직렬화 구현 using MemoryPack; packagename => MemoryPack

[MemoryPackable]
public partial struct MovePacket
{
    public float X;
    public float Y;
    public float Z;
}

// 싱글쓰레드에 가까웠던 3.5 SocketAsyncEventArgs core 라이브러리를 .net 8 async zero gc 에 맞게 포팅!

namespace Server.SocketEngine
{
    // ==========================================
    // 4. AsyncSocketServer
    //  주로 Accept 루프 관리
    // ==========================================
    public class AsyncSocketServer
    {
        private Socket? _listenSocket;
        private readonly Func<Socket, BufferManager, AsyncSocket> _sessionFactory;
        private readonly BufferManager _bufferManager;
        private readonly SocketAsyncEventArgs _acceptArgs;
        private volatile bool _isStopped = false;

        private ILogger CommonLogger;

        public AsyncSocketServer(Func<Socket, BufferManager, AsyncSocket> sessionFactory, ILogger cl, int initialBufferSize = 4096, int maxPreAllocated = 1000)
        {
            CommonLogger = cl;
            _sessionFactory = sessionFactory;
            _bufferManager = new BufferManager(maxPreAllocated, initialBufferSize);

            _acceptArgs = new SocketAsyncEventArgs();
            _acceptArgs.Completed += (s, e) => OnAcceptCompleted(e);
        }

        
        public void Start(int port, string ipaddress = "0.0.0.0", int backlog = 100)
        {
            

            _listenSocket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            if("0.0.0.0" == ipaddress)
                _listenSocket.Bind(new IPEndPoint(IPAddress.Any, port));
            else
                _listenSocket.Bind(new IPEndPoint(System.Net.IPAddress.Parse(ipaddress), port));
            _listenSocket.Listen(backlog);


            StartAccept();
        }

        public void Stop()
        {
            _isStopped = true;
            try
            {
                _listenSocket?.Close();
            }
            catch { }
        }

        private void StartAccept()
        {
            // 재사용을 위해 이전 수락 소켓 클리어
            _acceptArgs.AcceptSocket = null;

            bool pending = _listenSocket?.AcceptAsync(_acceptArgs) ?? false;
            if (!pending)
            {
                OnAcceptCompleted(_acceptArgs);
            }
        }

        private void OnAcceptCompleted(SocketAsyncEventArgs e)
        {
            // Accept 작업인지 검증 (안전 장치)
            if (e.LastOperation == SocketAsyncOperation.Accept)
            {
                HandleAcceptedSocket(e);
            }

            // 다음 손님을 받기 위해 바통 터치
            if (!_isStopped)
            {
                StartAccept();
            }
        }

        // 내부 호출: 신규 클라이언트 소켓 생성 및 수신 등록
        internal void HandleAcceptedSocket(SocketAsyncEventArgs e)
        {
            try
            {
                if (e.SocketError == SocketError.Success && e.AcceptSocket != null)
                {
                    // 앞서 설계한 자식 세션 생성 (GatewaySession)
                    var session = _sessionFactory(e.AcceptSocket, _bufferManager);
                    session.OnNewSocket();
                    session.StartReceive();
                }
            }
            catch (Exception ex)
            {
                //Logger.LogError("Failed to create client session", ex);
                try { e.AcceptSocket?.Close(); } catch { }
            }
            

        }


    }
}
