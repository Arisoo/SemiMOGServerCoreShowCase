using Grpc.Core;
using Server.Network.Grpc;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

// matchmaker와의 통신은 정통 RPC sync call 방식만 존재

namespace RoomMaker
{
    // matchmaker relations
    public partial class RoomMakerServiceImpl : RoomMakerService.RoomMakerServiceBase
    {

        public override async Task<CreateRoomResponse> CreateRoom(CreateRoomRequest request, ServerCallContext context)
        {            
            // 서버 셧다운 중에는 신규 매치 요청을 거부
            if (_lifetime.ApplicationStopping.IsCancellationRequested)
            {
                return new CreateRoomResponse { Success = false, ErrorMessage = "RoomMaker 서버가 종료 중입니다." };
            }
            // 개선, CachedActiveMatches 를 둬서, 요청시 증가시킨다.
            var targetSession = Rooms.Values.OrderBy(s => s.EstimatedLoad).FirstOrDefault();
            if (targetSession == null)
                return new CreateRoomResponse { Success = false, ErrorMessage = "가용 룸 없음" };
            targetSession.BeginCreation();

            bool isSuccess = false;
            var correlationId = Guid.NewGuid().ToString();

            // 1. 요청 등록 (원하는 반환 타입을 제네릭으로 지정)
            var replyTask = targetSession.RegisterRequest<CreateRoomReply>(correlationId);

            // 2. 패킷 전송
            var ask = new CreateRoomAsk { MatchId = request.MatchId, GameMode = request.GameMode };
            ask.PlayerIds.AddRange(request.PlayerIds);
            await targetSession.OutgoingWriter.WriteAsync(new MakerToRoomMessage
            {
                CorrelationId = correlationId,
                CreateRoomAsk = ask,
            }, context.CancellationToken);

            try
            {
                // todo 500 -> 5 으로 돌려놔
                using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(500));
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(context.CancellationToken, timeoutCts.Token);

                // 3. 정확한 타입으로 await (별도 캐스팅 불필요!)
                CreateRoomReply reply = await replyTask.WaitAsync(linked.Token);
                isSuccess = reply.Success;
                return new CreateRoomResponse { Success = reply.Success, RoomIp = reply.RoomIp, RoomPort = reply.RoomPort, RoomToken = reply.RoomToken };
            }
            catch (Exception ex)
            {                
                targetSession.CancelRequest(correlationId);
                return new CreateRoomResponse { Success = false, ErrorMessage = "타임아웃 또는 실패" };
            }
            finally // finally는 예외가 발생했던 안했던 return 문 전에 반드시 실행된다.
            {
                targetSession.EndCreation(isSuccess);
            }
        }
    }
}
