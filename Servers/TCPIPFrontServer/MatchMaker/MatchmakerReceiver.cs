using Grpc.Core;
using Grpc.Health.V1;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Server.Network.Grpc;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TCPIPFrontServer.MatchMaker
{
    // matchmaker가 모드별로 분리된 경우 matchmaker에 맞게 분리 필요
    public class MatchmakerReceiver(
    Health.HealthClient healthClient,
    MatchService.MatchServiceClient matchClient,
    ILogger<MatchmakerReceiver> logger) : BackgroundService
    {
        private readonly string _gatewayId = $"{Guid.NewGuid().ToString()}";


        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    // 1. MatchMaker 상태 체크
                    logger.LogInformation("[Gateway] MatchMaker Health Check 확인 중...");
                    await EnsureMatchMakerHealthyAsync(stoppingToken);

                    // 2. 알림 세션 구독 (Notification Listener)
                    logger.LogInformation("[Gateway] MatchMaker Notification 스트림 연결 시작 (ID: {Id})", _gatewayId);
                    await SubscribeNotificationStreamAsync(stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "[Gateway] MatchMaker 세션 종료. 3초 후 재연결 시도.");
                    await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
                }
            }
        }

        private async Task EnsureMatchMakerHealthyAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var res = await healthClient.CheckAsync(new HealthCheckRequest { Service = "" }, cancellationToken: ct);
                    if (res.Status == HealthCheckResponse.Types.ServingStatus.Serving)
                        return;
                }
                catch (RpcException) { }

                await Task.Delay(TimeSpan.FromSeconds(2), ct);
            }
        }

        private async Task SubscribeNotificationStreamAsync(CancellationToken ct)
        {
            var headers = new Metadata { { "gateway-id", _gatewayId } };
            using var call = matchClient.SubscribeGatewaySession(headers, cancellationToken: ct);

            // MatchMaker가 Push한 비동기 알림 처리 루프 (Fire-and-forget 수신)
            await foreach (var noti in call.ResponseStream.ReadAllAsync(ct))
            {
                logger.LogInformation("[Gateway] 매칭 성사 알림 수신: Ticket={TicketId}, Room={Ip}:{Port}",
                    noti.MatchTicketId, noti.RoomIp, noti.RoomPort);

                // TODO: 해당 Ticket에 속한 클라이언트 세션(Unity 소켓)으로 진입 정보 포워딩
            }
        }
    }
}
