using Grpc.Core;
using Grpc.Health.V1;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Server.Network.Grpc;

namespace RoomServer;

public class RoomMakerReceiver(
    Health.HealthClient healthClient,
    RoomMakerService.RoomMakerServiceClient roomMakerClient,
    ILogger<RoomMakerReceiver> logger) : BackgroundService
{
    private readonly string _roomId = $"{Guid.NewGuid().ToString()}";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Step 1: Health Check 통과 대기
                logger.LogInformation("[Room] RoomMaker Health Checking...");
                await WaitForHealthyAsync(stoppingToken);
                logger.LogInformation("[Room] RoomMaker Healthy 확인 완료. 스트림 세션 등록 시작.");

                // Step 2: Bidi Streaming 세션 확립 및 루프 실행
                await RunStreamingSessionAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "[Room] RoomMaker 세션 끊김. 3초 후 재연결 시도...");
                await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
            }
        }
    }

    private async Task WaitForHealthyAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                // 서버 측에서 AddCheck("RoomMaker", ...)를 작성했더라도, ASP.NET Core의 Grpc.AspNetCore.HealthChecks는 기본적으로 **빈 문자열("", 전체 서버 상태)**에만 매핑되며 "RoomMaker"라는 서비스 키로는 매핑되지 않습니다                
                var res = await healthClient.CheckAsync(new HealthCheckRequest { Service = "" }, cancellationToken: ct);
                if (res.Status == HealthCheckResponse.Types.ServingStatus.Serving)
                    return;
            }
            catch (RpcException ex)
            {
                logger.LogWarning("[Room] RoomMaker 헬스체크 실패({Status}). 2초 후 재시도", ex.StatusCode);
            }
            await Task.Delay(TimeSpan.FromSeconds(2), ct);
        }
    }

    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private async Task RunStreamingSessionAsync(CancellationToken ct)
    {        
        using var call = roomMakerClient.RegisterRoomWorker(cancellationToken: ct);

        // 1) 3초 주기 Heartbeat 송신 백그라운드 태스크
        var heartbeatTask = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                await _sendLock.WaitAsync(ct);
                await call.RequestStream.WriteAsync(new RoomToMakerMessage
                {
                    Heartbeat = new RoomHeartbeat { RoomId = _roomId, ActiveMatches = 0 }
                }, ct);
                _sendLock.Release();
                await Task.Delay(TimeSpan.FromSeconds(3), ct);
            }
        }, ct);

        // 2) RoomMaker의 역방향 Ask 수신 루프, 응답은 송신채널에 담지 않고 처리문맥에서 호출
        // ResponseStream => read(), RequestStream => write()에 해당된다.
        //  ResponseStream: gRPC에서 이 룸서버가 클라이언트이니 요청에 응답은 ResponseStream온다. BIDI 방식에선 서버 푸쉬도 여기로 온ㄷ
        //  RequestStream: 서버로 보내는것은 이 파이프라인을 통해 처리한다.
        await foreach (var msg in call.ResponseStream.ReadAllAsync(ct))
        {
            if (msg.PayloadCase == MakerToRoomMessage.PayloadOneofCase.CreateRoomAsk)
            {
                // todo 실제 방생성 처리기를 통해 처리한다. 
                logger.LogInformation("[Room] CreateRoomAsk 수신: MatchId={MatchId}", msg.CreateRoomAsk.MatchId);

                var reply = await GameRooms.GameRoom.CreateRoomAsync(msg.CreateRoomAsk);
                // 방 인스턴스 생성 처리 후 응답 전송
                //  룸서버가 client에 대해 리스닝하고 있는 ip, port를 실어준다. alb로 맵핑되어 있으면 alb정보를
                //      룸서버는 alb로 로드밸런싱되는게 아니니 주의, RoomMaker 가 로드밸런싱 함
                await _sendLock.WaitAsync(ct);
                await call.RequestStream.WriteAsync(new RoomToMakerMessage
                {
                    CorrelationId = msg.CorrelationId,
                    CreateRoomReply = reply
                }, ct);
                _sendLock.Release();
            }
        }

        await heartbeatTask;
    }
}