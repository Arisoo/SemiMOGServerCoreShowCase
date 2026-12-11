using Microsoft.Extensions.Logging;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace Server.SocketEngine
{
    // ==========================================
    // 3. AsyncSocket (동시 Read/Write/Close 보장)
    // ==========================================
    public partial class AsyncSocket
    {
        protected ILogger CommonLogger;


        private static long _globalSessionSequence = 0;
        public long SessionId { get; }

        private Socket? _socket;
        private readonly BufferManager _bufferManager;

        private readonly SocketAsyncEventArgs _recvArgs;
        private readonly SocketAsyncEventArgs _sendArgs;
        private byte[] _recvBuffer;
        private bool _isRecvFromSharedPool;

        // Send 큐 및 플래그 (1: 전송 중, 0: 대기)
        private readonly ConcurrentQueue<ArraySegment<byte>> _sendQueue = new();
        private int _isSending = 0;
        private int _isClosed = 0;

        #region interface part AsyncSocket을 상속받은 실제 세션클래스가 구현해야함
        public virtual void OnNewSocket()
        {
        }
        protected virtual void OnReceive(byte[] buffer, int offset, int count)
        {
        }

        /// <summary>
        /// Close()를 호출하면 트리거 됨!
        /// </summary>
        protected virtual void OnClose()
        {
        }
        #endregion

        public AsyncSocket(Socket socket, BufferManager bufferManager, ILogger logger)
        {
            CommonLogger = logger;
            SessionId = Interlocked.Increment(ref _globalSessionSequence);
            _socket = socket;
            _bufferManager = bufferManager;

            // Recv SAEA 세팅
            _recvBuffer = _bufferManager.Rent(out _isRecvFromSharedPool);
            _recvArgs = new SocketAsyncEventArgs();
            _recvArgs.SetBuffer(_recvBuffer, 0, _recvBuffer.Length);
            _recvArgs.Completed += OnIOCompleted;

            // Send SAEA 세팅
            _sendArgs = new SocketAsyncEventArgs();
            _sendArgs.Completed += OnIOCompleted;
        }

        private void OnIOCompleted(object? sender, SocketAsyncEventArgs e)
        {
            switch (e.LastOperation)
            {
                case SocketAsyncOperation.Receive:
                    ProcessReceive(e);
                    break;
                case SocketAsyncOperation.Send:
                    ProcessSend(e);
                    break;
                default:
                    Close();
                    break;
            }
        }


        /// <summary>
        /// 해당 연결 종료 요청
        ///     타계층에서 호출 가능
        /// </summary>
        public void Close()
        {
            if (Interlocked.Exchange(ref _isClosed, 1) != 0)
                return;

            try
            {
                _socket?.Shutdown(SocketShutdown.Both);
            }
            catch { }
            finally
            {
                _socket?.Close();
                _socket = null;
            }

            _bufferManager.Return(_recvBuffer, _isRecvFromSharedPool);
            _recvArgs.Dispose();
            _sendArgs.Dispose();

            OnClose();
        }
    }
}
