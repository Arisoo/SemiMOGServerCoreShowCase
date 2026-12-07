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
    public class AsyncSocket
    {
        private Socket? _socket;
        private readonly IAsyncSocketServerReceiver _receiver;
        private readonly BufferManager _bufferManager;

        private readonly SocketAsyncEventArgs _recvArgs;
        private readonly SocketAsyncEventArgs _sendArgs;
        private byte[] _recvBuffer;
        private bool _isRecvFromSharedPool;

        // Send 큐 및 플래그 (1: 전송 중, 0: 대기)
        private readonly ConcurrentQueue<ArraySegment<byte>> _sendQueue = new();
        private int _isSending = 0;
        private int _isClosed = 0;

        public AsyncSocket(Socket socket, IAsyncSocketServerReceiver receiver, BufferManager bufferManager)
        {
            _socket = socket;
            _receiver = receiver;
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

        public void StartReceive()
        {
            if (_isClosed == 1) return;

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

        // 도메인 로직에서 호출 (Multi-thread safe)
        public void PostSendAsync(byte[] data, int offset, int count)
        {
            if (_isClosed == 1) return;

            // 보낼 데이터를 큐에 삽입
            _sendQueue.Enqueue(new ArraySegment<byte>(data, offset, count));

            // 경합 상태에서 단 하나의 스레드만 실제 전송 루틴에 진입하도록 제어
            if (Interlocked.CompareExchange(ref _isSending, 1, 0) == 0)
            {
                FlushSendQueue();
            }
        }

        private void FlushSendQueue()
        {
            if (_isClosed == 1) return;

            if (_sendQueue.TryDequeue(out ArraySegment<byte> segment))
            {
                _sendArgs.SetBuffer(segment.Array, segment.Offset, segment.Count);

                try
                {
                    bool pending = _socket?.SendAsync(_sendArgs) ?? false;
                    if (!pending)
                    {
                        ProcessSend(_sendArgs);
                    }
                }
                catch (Exception)
                {
                    Close();
                }
            }
            else
            {
                // 보낼 데이터가 없음 -> Sending 플래그 해제
                Interlocked.Exchange(ref _isSending, 0);

                // 플래그를 내리는 도중 데이터가 추가로 인큐되었을 경우를 대비한 Double Check
                if (!_sendQueue.IsEmpty && Interlocked.CompareExchange(ref _isSending, 1, 0) == 0)
                {
                    FlushSendQueue();
                }
            }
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

        private void ProcessReceive(SocketAsyncEventArgs e)
        {
            if (e.BytesTransferred > 0 && e.SocketError == SocketError.Success)
            {
                // 수신 콜백 전달
                _receiver.OnReceive(this, e.Buffer!, e.Offset, e.BytesTransferred);

                // 반복 Receive
                StartReceive();
            }
            else
            {
                Close();
            }
        }

        private void ProcessSend(SocketAsyncEventArgs e)
        {
            if (e.SocketError == SocketError.Success)
            {
                // 다음 큐 데이터 처리
                FlushSendQueue();
            }
            else
            {
                Close();
            }
        }

        // 동시다발적 Close 호출 시에도 단 1회만 리소스 정리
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

            _receiver.OnClose(this);
        }
    }
}
