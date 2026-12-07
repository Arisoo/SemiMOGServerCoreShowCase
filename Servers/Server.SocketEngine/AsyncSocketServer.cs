using MemoryPack;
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
        private readonly IAsyncSocketServerReceiver _receiver;
        private readonly BufferManager _bufferManager;
        private readonly SocketAsyncEventArgs _acceptArgs;

        public AsyncSocketServer(IAsyncSocketServerReceiver receiver, int initialBufferSize = 4096, int maxPreAllocated = 1000)
        {
            _receiver = receiver;
            _bufferManager = new BufferManager(maxPreAllocated, initialBufferSize);

            _acceptArgs = new SocketAsyncEventArgs();
            _acceptArgs.Completed += (s, e) => ProcessAccept(e);
        }

        public void Start(int port, int backlog = 100)
        {
            _listenSocket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            _listenSocket.Bind(new IPEndPoint(IPAddress.Any, port));
            _listenSocket.Listen(backlog);

            StartAccept();
        }

        private void StartAccept()
        {
            // 재사용을 위해 이전 수락 소켓 클리어
            _acceptArgs.AcceptSocket = null;

            bool pending = _listenSocket?.AcceptAsync(_acceptArgs) ?? false;
            if (!pending)
            {
                ProcessAccept(_acceptArgs);
            }
        }

        private void ProcessAccept(SocketAsyncEventArgs e)
        {
            if (e.SocketError == SocketError.Success && e.AcceptSocket != null)
            {
                accept_newclient_socket(e.AcceptSocket);
            }

            // 반복 호출
            StartAccept();
        }

        // 내부 호출: 신규 클라이언트 소켓 생성 및 수신 등록
        internal void accept_newclient_socket(Socket clientSocket)
        {
            var asyncSocket = new AsyncSocket(clientSocket, _receiver, _bufferManager);
            _receiver.OnNewSocket(asyncSocket);

            start_receive(asyncSocket);
        }

        // 내부 호출: 수신 시작
        internal void start_receive(AsyncSocket socket)
        {
            socket.StartReceive();
        }
    }
}
