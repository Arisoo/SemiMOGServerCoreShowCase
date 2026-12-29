using Google.Protobuf;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Server.Network.Grpc;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace RoomMaker
{
    // RoomServer relations
    public partial class RoomMakerServiceImpl : RoomMakerService.RoomMakerServiceBase
    {
        /// <summary>
        /// 이 함수는 RegisterRoomWorker 라는 메시지를 보내면 독립된 타스크로 파생되고, 호출측은 대기하지 않는다.
        ///     이 타스크는 내부에서 수신루프/종료처리 + 송신타스크 파생 시킨다.
        /// </summary>
        /// <param name="requestStream"></param>
        /// <param name="responseStream"></param>
        /// <param name="context"></param>
        /// <returns></returns>
        public override async Task RegisterRoomWorker(
    IAsyncStreamReader<RoomToMakerMessage> requestStream,
    IServerStreamWriter<MakerToRoomMessage> responseStream,
    ServerCallContext context)
        {
            string? currentRoomId = null;
            var channel = Channel.CreateUnbounded<MakerToRoomMessage>(new UnboundedChannelOptions { SingleReader = true });
            RoomServerSession? session = null;

            // 서버 셧다운 토큰과 연결 해제 토큰을 연동
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
                context.CancellationToken,
                _lifetime.ApplicationStopping);

            var cancellationToken = linkedCts.Token;

            // 1. 송신 루프, await 하지 않고 독립타스크로 파생
            var writerTask = Task.Run(async () =>
            {
                try
                {
                    await foreach (var msg in channel.Reader.ReadAllAsync(cancellationToken))
                    {
                        await responseStream.WriteAsync(msg);
                    }
                }
                catch (OperationCanceledException)
                {
                    // 서버 종료, 취소 토큰 동작 시 정상 종료 흐름이므로 무시 (또는 Debug 레벨 로깅)
                }
                catch (RpcException ex) when (ex.StatusCode is StatusCode.Cancelled or StatusCode.Unavailable)
                {
                    // 클라이언트 단절 시 매우 흔하게 발생하는 정상적인 통신 종료 예외
                    _logger.LogDebug("[RoomMaker] 송신 중 클라이언트 연결 단절 감지: {RoomId}", currentRoomId);
                }
                catch (Exception ex)
                {
                    // 버그, 메모리 부족, 예상치 못한 치명적 예외 (Catch-All)
                    _logger.LogError(ex, "[RoomMaker] 송신 루프(writerTask) 예기치 못한 에러: {RoomId}", currentRoomId);
                }
            });

            // 2. 수신 루프 및 세션 유지, RegisterRoomWorker가 no await async 로 invoke되어서, 이 타스크 자체를 리시브루프용으로 사용
            //  루프가가능한 이유 => IAsyncStreamReader<T>.ReadAllAsync() + await foreach (비동기 스트림, IAsyncEnumerable<T>)
            /*
             * 일반적인 foreach는 메모리에 있는 컬렉션(List, Array 등)을 끝까지 순회하면 즉시 루프를 빠져나옵니다.
             * 하지만 await foreach는 **"메시지가 올 때까지 스레드를 블로킹하지 않고 대기(Wait)하는 비동기 큐"**처럼 동작합니다.
             */
            try
            {
                await foreach (var msg in requestStream.ReadAllAsync(cancellationToken))
                {
                    switch (msg.PayloadCase)
                    {
                        case RoomToMakerMessage.PayloadOneofCase.Heartbeat:
                            if (currentRoomId == null)
                            {
                                // 우선 roomid는 관리목적이고, 고유한 값을 roomserver가 직접 주는 형태
                                currentRoomId = msg.Heartbeat.RoomId;
                                session = new RoomServerSession
                                {
                                    RoomId = currentRoomId,
                                    OutgoingWriter = channel.Writer,
                                    
                                };
                                Rooms[currentRoomId] = session;
                                _logger.LogInformation("[RoomMaker] Room 등록 완료: {RoomId}", currentRoomId);
                            }
                            session.UpdateReportedMatches(msg.Heartbeat.ActiveMatches);
                            break;

                        case RoomToMakerMessage.PayloadOneofCase.CreateRoomReply:
                            if (session != null && session.TryCompleteRequest(msg.CorrelationId, msg.CreateRoomReply))
                            {
                                /*
                                 * 1 - await 기법으로 CreateRoom 오퍼레이션을 처리하기에
                                 *  CreateRoomAsk 의 응답 후속 처리는 CreateRoom() 함수 아래 맥락에서 처리하고 있음
                                 *  CreateRoomReply reply = await replyTask.WaitAsync(linked.Token);
                                 *  따라서 여기선 EventSet 하는것 외엔 할게 없다.
                                 * 2 - 만일 no await full async 로 처리한다면
                                 *  CreateRoom에선 송신하고 즉시 완료하고
                                 *  CreateRoomReply에서 실제 요청측인 MatchMaker에게 응답을줘야한다. 
                                 *  이때 MatchMaker측도 비동기로 이어서 처리가 되어야하는 불편사항이 있다.
                                 *  분명히 정통 synchronous RPC 하였는데도 말이다.
                                 * 결론: MatchMaker는 정통 RPC이다. 따라서 service측 구현도 호출문맥안에서 동기적으로 응답을 줘야한다.
                                 *  그러라고 await 쓰는거다~
                                */
                            }
                            break;
                    }
                }
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.Cancelled)
            {
                _logger.LogWarning("[RoomMaker] Room 클라이언트 연결 취소됨: {RoomId}", currentRoomId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[RoomMaker] Room 세션 중 예외 발생: {RoomId}", currentRoomId);
            }
            finally
            {
                // [종료처리기 1] 특정 Room 연결 단절 시 세션 자원 정리
                if (currentRoomId != null)
                {
                    Rooms.TryRemove(currentRoomId, out _);
                    _logger.LogInformation("[RoomMaker] Room 목록에서 제거됨: {RoomId}", currentRoomId);
                }

                // 대기 중이던 RPC 요청 취소 처리 (타임아웃까지 기다리지 않게 즉시 해제)
                session?.CleanupPendingRequests("연결 종료");

                // 송신 채널 닫기 및 백그라운드 태스크 대기
                channel.Writer.TryComplete();
                await writerTask;
            }
        }
    }
}
