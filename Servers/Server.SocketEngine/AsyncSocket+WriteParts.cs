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
        /// 전송요청
        ///     도메인등 실제 사용계층에서 호출 가능
        ///     Async 이지만 await 를 쓰라는건 아님!
        /// </summary>
        /// <param name="data">당연히 보안처리 완료된 byte array 여야겠죠?</param>
        /// <param name="offset"></param>
        /// <param name="count"></param>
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

            // 재귀 대신 루프를 통해 스택 오버플로우 방지
            while (_sendQueue.TryDequeue(out ArraySegment<byte> segment))
            {
                _sendArgs.SetBuffer(segment.Array, segment.Offset, segment.Count);

                try
                {
                    // true => IO_Pending OnIOCompleted 후속 호출됨
                    if (_socket?.SendAsync(_sendArgs) ?? false)
                        return;

                    // false => OnIOCompleted 호출안됨,
                    //  실제 전송 완료된건지? 에러가 난건지는 Tcp/Ip 계층의 책임이다.
                    //  후속 에러여부는 다음 SendAsync나 현재 Read Pending에서 에러가 통보된다.
                    if (_sendArgs.SocketError != SocketError.Success)
                    {
                        Close();
                        return;
                    }
                }
                catch (Exception)
                {
                    Close();
                    return;
                }
            }

            // 큐가 완전히 비었을 때 플래그 해제
            Interlocked.Exchange(ref _isSending, 0);

            // 플래그 내리는 중 들어온 데이터 이중 체크
            if (!_sendQueue.IsEmpty && Interlocked.CompareExchange(ref _isSending, 1, 0) == 0)
            {
                FlushSendQueue(); // 이때는 큐가 다시 돌기 시작하므로 안전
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
    }
}
