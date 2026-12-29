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
        // Scatter/Gather 및 부분 전송 처리를 위한 전용 리스트 (단일 스레드 순차 접근 보장)
        private readonly List<ArraySegment<byte>> _sendPendingList = new(64);
        private const int MaxBatchCount = 64; // 1회 Syscall에 묶을 최대 패킷 수
        private int _isSending = 0;
        protected int _isCloseRequested = 0;

        #region interface part AsyncSocket을 상속받은 실제 세션클래스가 구현해야함
        public virtual void OnNewSocket() { }
        protected virtual void OnReceive(byte[] buffer, int offset, int count) { }
        protected virtual void OnProcessAfterClose() { }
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
        /// 해당 연결을 강제로 종료 시키고 OnClose()[후속처리] 를 호출 함
        ///     타계층에서 호출 가능
        /// </summary>
        public void Close()
        {
            if (Interlocked.Exchange(ref _isCloseRequested, 1) != 0)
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

            // [보완 3: 메모리 누수 방지]
            // 소켓 종료 시 큐에 남아있던 전송용 바이트 버퍼들을 즉시 비워 GC 수거 대상화
            _sendQueue.Clear();
            _sendPendingList.Clear();
            _sendArgs.BufferList = null;

            _bufferManager.Return(_recvBuffer, _isRecvFromSharedPool);
            _recvArgs.Dispose();
            _sendArgs.Dispose();

            OnProcessAfterClose();
        }

        public void DelayedClose(int milliseconds = 3000)
        {
            // Fire-and-forget 비동기 실행 (스레드를 블로킹하지 않음)
            _ = CloseAfterDelayAsync(milliseconds);
        }

        private async Task CloseAfterDelayAsync(int milliseconds)
        {
            try
            {
                // 3초 동안 대기 (스레드 점유 없이 타이머로만 동작)
                await Task.Delay(milliseconds).ConfigureAwait(false);
            }
            catch
            {
                // Task 취소 등의 예외 방어
            }
            finally
            {
                // 이미 Close() 내부의 Interlocked.Exchange(ref _isClosed, 1)로 인해
                // 이 3초 사이에 클라이언트가 먼저 끊더라도 중복 Close 방어가 안전하게 작동합니다.
                Close();
            }
        }
    }
}
