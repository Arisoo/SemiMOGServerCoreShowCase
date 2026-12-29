using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace Server.SocketEngine
{
    /*
     
    26-12-18 개선
        Scatter/Gather 배칭 (BufferList): 
            큐에 쌓인 패킷들을 최대 64개까지 한 번에 묶어 단 한 번의 SendAsync 시스템 콜로 전송합니다 (2코어 CPU 사용량 대폭 절감).
        TCP 부분 전송(Partial Send) 완벽 방어: 
            BytesTransferred < 요청 크기인 경우
                전송 완료된 세그먼트는 제거
                덜 보낸 세그먼트는 남은 오프셋/길이를 재계산하여 다음 루프에서 마저 전송합니다 (스트림 데이터 깨짐 방지).
        동기 완료 시 재귀 호출 제거: 
            동기 완료가 연속 발생해도 스택 오버플로우가 나지 않도록 while(true) 루프로 안전하게 소비
          
     
     */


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
            if (0 != Volatile.Read(ref _isCloseRequested)) return;

            // 보낼 데이터를 큐에 삽입
            //  ArraySegment는 data를 레퍼런스함~
            _sendQueue.Enqueue(new ArraySegment<byte>(data, offset, count));

            // 경합 상태에서 단 하나의 스레드만 실제 전송 루틴에 진입하도록 제어
            if (Interlocked.CompareExchange(ref _isSending, 1, 0) == 0)
            {
                FlushSendQueue();
            }
        }

        private void FlushSendQueue()
        {
            // _sendQueue.Enqueue 한후, close 되면 이 문맥에서 _sendQueue를 비우지 못한다.
            //  _isCloseRequested 가 먼저 셋팅되고 _sendQueue가 비워지기 때문이다.
            //if (0 != Volatile.Read(ref _isCloseRequested)) return;

            while (true)
            {
                // 1. [보완 1: Scatter/Gather 배칭]
                // 이전 전송에서 남은 데이터(부분 전송 분량)가 없다면 큐에서 여러 개를 한 번에 인출
                if (_sendPendingList.Count == 0)
                {
                    while (_sendQueue.TryDequeue(out ArraySegment<byte> segment))
                    {
                        _sendPendingList.Add(segment);
                        if (_sendPendingList.Count >= MaxBatchCount)
                            break; // 1회 Syscall 상한선
                    }
                }

                // 2. 더 이상 보낼 데이터가 없는 경우 플래그 해제
                if (_sendPendingList.Count == 0)
                {
                    Interlocked.Exchange(ref _isSending, 0);

                    // 플래그를 내리는 찰나에 새로 들어온 데이터가 있는지 이중 체크
                    if (!_sendQueue.IsEmpty && Interlocked.CompareExchange(ref _isSending, 1, 0) == 0)
                    {
                        continue; // 다른 스레드가 진입하지 못했으므로 현재 스레드가 계속 처리
                    }
                    return; // 완전히 비었으므로 안전하게 탈출
                }

                // 3. BufferList 바인딩 및 전송
                //  Close() 동시 호출로 인한 _socket == null은 예외가 던져지게 된다.
                try
                {
                    _sendArgs.BufferList = _sendPendingList;

                    // true => 비동기 I/O 대기 (ProcessSend 콜백으로 제어권 이관)
                    if (_socket?.SendAsync(_sendArgs) ?? false)
                        return;

                    // false => 동기 완료: 아래 ProcessSendResult에서 즉시 처리 후 while 루프 계속
                }
                catch (Exception)
                {
                    Close();
                    return;
                }

                // 4. 동기적으로 즉시 완료된 경우의 결과 처리
                if (!ProcessSendResult(_sendArgs.BytesTransferred, _sendArgs.SocketError))
                {
                    return; // 에러로 인해 소켓 Close 됨
                }
            }
        }

        private void ProcessSend(SocketAsyncEventArgs e)
        {
            // 비동기 완료 후 호출됨
            if (ProcessSendResult(e.BytesTransferred, e.SocketError))
            {
                // 남은 부분 전송 데이터나 새로 인입된 큐 데이터를 마저 플러시
                FlushSendQueue();
            }
        }

        /// <summary>
        /// 전송 결과를 검증하고, [부분 전송(Partial Send)]을 처리하는 핵심 루틴
        /// </summary>
        /// <returns>정상 처리 여부 (false 시 소켓 종료)</returns>
        private bool ProcessSendResult(int bytesTransferred, SocketError socketError)
        {
            if (socketError != SocketError.Success || bytesTransferred == 0)
            {
                Close();
                return false;
            }

            // [보완 2: TCP 부분 전송(Partial Send) 방어 로직]
            int sent = bytesTransferred;
            int fullySentCount = 0;

            for (int i = 0; i < _sendPendingList.Count; i++)
            {
                var segment = _sendPendingList[i];

                if (sent >= segment.Count)
                {
                    // 해당 세그먼트는 100% 전송 완료
                    sent -= segment.Count;
                    fullySentCount++;
                }
                else
                {
                    // 일부만 전송됨: 남은 오프셋과 길이를 재계산하여 슬롯 갱신
                    //  여기서도 segemnt.Array는 최초PostSendAsync(data)에서 넘어겨받은 data 의 레퍼런스이다.
                    //  send자체가 원본을 건드리면 안되는 맥락이다. 그래서 offset, count가 존재함
                    _sendPendingList[i] = new ArraySegment<byte>(
                        segment.Array!,
                        segment.Offset + sent,
                        segment.Count - sent
                    );
                    sent = 0;
                    break;
                }
            }

            // 완전히 전송된 세그먼트들만 앞에서부터 일괄 제거
            if (fullySentCount > 0)
            {
                _sendPendingList.RemoveRange(0, fullySentCount);
            }

            // BufferList 바인딩 해제 (메모리 핀 해제 및 다음 번 SAEA 재사용 준비)
            _sendArgs.BufferList = null;

            return true;
        }
    }
}
