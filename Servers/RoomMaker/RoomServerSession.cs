using Google.Protobuf;
using Server.Network.Grpc;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Channels;
using System.Threading.Tasks;

/*
 * gRPC는 기본적으로 서버가 클라이언트를 await 호출할 수 없는 구조
 * 이를 해결하기 위해 Bidi Streaming[양방향 스트리밍(Bidirectional Streaming, Bidi Streaming] 파이프라인에 Correlation ID와 TaskCompletionSource를 엮어 Reverse RPC 패턴을 구현
*/
namespace RoomMaker
{
    /// <summary>
    /// 응답 타입과 무관하게 컬렉션(Dictionary)에서 보관 및 완료 처리하기 위한 공통 인터페이스
    /// </summary>
    public interface IPendingRequest
    {
        bool TrySetResult(IMessage response);
        bool TrySetException(Exception exception);
        bool TrySetCanceled();
    }

    /// <summary>
    /// 호출 측에서는 정확한 제네릭 타입(TResponse)으로 await 할 수 있게 해주는 타입 세이프 래퍼
    /// </summary>
    public class PendingRequest<TResponse> : IPendingRequest where TResponse : class, IMessage
    {
        private readonly TaskCompletionSource<TResponse> _tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<TResponse> Task => _tcs.Task;

        public bool TrySetResult(IMessage response)
        {
            if (response is TResponse typedResponse)
            {
                return _tcs.TrySetResult(typedResponse);
            }

            return _tcs.TrySetException(new InvalidCastException(
                $"응답 타입 불일치: 기대한 타입={typeof(TResponse).Name}, 실제 수신된 타입={response?.GetType().Name}"));
        }

        public bool TrySetException(Exception exception) => _tcs.TrySetException(exception);
        public bool TrySetCanceled() => _tcs.TrySetCanceled();
    }
    public class RoomServerSession
    {
        public string RoomId { get; set; } = string.Empty;
        // 1. 룸 서버가 하트비트로 보고한 실제 활성 방 개수
        private int _reportedActiveMatches;

        // 2. 현재 방 생성을 요청하고 응답을 기다리고 있는 중인 In-Flight 요청 수
        private int _inFlightCreations;

        // [핵심] 최적 룸 선택 기준: 확정된 방 개수 + 현재 생성 중인 요청 수
        public int EstimatedLoad => Volatile.Read(ref _reportedActiveMatches) + Volatile.Read(ref _inFlightCreations);

        // 하트비트 수신 시 호출 (확정 방 개수 갱신)
        public void UpdateReportedMatches(int matches)
        {
            Interlocked.Exchange(ref _reportedActiveMatches, matches);
        }
        // 방 생성 시작 시 (In-Flight 증가)
        public void BeginCreation()
        {
            Interlocked.Increment(ref _inFlightCreations);
        }

        // 방 생성 종료 시 (성공/실패/타임아웃 무관하게 In-Flight 차감)
        public void EndCreation(bool success)
        {
            Interlocked.Decrement(ref _inFlightCreations);
            if (success)
            {
                // 다음 하트비트(1~2초 후)가 오기 전까지의 공백을 메우기 위해 확정 카운트를 낙관적으로 1 올려둠
                Interlocked.Increment(ref _reportedActiveMatches);
            }
        }

        public ChannelWriter<MakerToRoomMessage> OutgoingWriter { get; set; } = null!;

        /// <summary>
        /// 룸서버에게 보낸 요청, 클라이언트의 응답을 대기하기 위해
        ///     gRPC는 서버에게 요청-응답을 sync await 하는 구조
        ///     클라이언트에게 메시지를 보내고 await하는 구조는 없다. 클라이언트측엔 service 구현이 안되어 있으니깐
        ///     그래서 요청키-응답키 형태의 값을 통해 처리를 해야하는데, 그것은 전송 연결 통로가 1개이기 때문이다.
        ///     HTTP처럼 요청단위로 연결이 생성되는구조가 아니기 때문이다.
        ///     1번 페이지 요청-1번 페이지 응답 하는것 처럼
        ///     즉 이 구조는 gRPC의 구조가 아니라, Event/Monitor 등을 통해 wait-awake 하는 구조이다.
        /// </summary>
        //public ConcurrentDictionary<string, TaskCompletionSource<CreateRoomReply>> PendingRequests { get; } = new();
        // [핵심] 특정 Reply 타입이 아닌, IPendingRequest 인터페이스로 보관
        private readonly ConcurrentDictionary<string, IPendingRequest> _pendingRequests = new();


        /// <summary>
        /// 새로운 역방향 RPC 요청을 등록하고, 지정한 타입(TResponse)의 Task를 반환
        /// </summary>
        public Task<TResponse> RegisterRequest<TResponse>(string correlationId) where TResponse : class, IMessage
        {
            var pending = new PendingRequest<TResponse>();
            _pendingRequests[correlationId] = pending;
            return pending.Task;
        }

        /// <summary>
        /// 클라이언트로부터 어떤 응답 패킷이든 도착했을 때 CorrelationId로 찾아 완료 처리
        /// </summary>
        public bool TryCompleteRequest(string correlationId, IMessage response)
        {
            if (_pendingRequests.TryRemove(correlationId, out var pending))
            {
                // await replyTask.WaitAsync 가 깨어나게 된다.
                return pending.TrySetResult(response);
            }
            return false;
        }

        /// <summary>
        /// 타임아웃 등으로 요청이 취소되었을 때 정리
        /// </summary>
        public void CancelRequest(string correlationId)
        {
            if (_pendingRequests.TryRemove(correlationId, out var pending))
            {
                pending.TrySetCanceled();
            }
        }

        /// <summary>
        /// 세션 종료 시 대기 중인 모든 요청을 즉시 실패(예외) 처리
        /// </summary>
        public void CleanupPendingRequests(string reason)
        {
            var ex = new OperationCanceledException($"세션 종료({RoomId}): {reason}");
            foreach (var (corrId, pending) in _pendingRequests)
            {
                if (_pendingRequests.TryRemove(corrId, out _))
                {
                    pending.TrySetException(ex);
                }
            }
        }
    }
}
