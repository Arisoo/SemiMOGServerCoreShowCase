using Common.DTO.GatewayServer;
using Grpc.Core;
using Grpc.Health.V1;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Server.Network.Grpc;
using Server.Network.GRPC.MatchMakers;
using Server.SocketEngine.ClientSessions;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TCPIPFrontServer.MatchMaker
{
    // matchmaker가 모드별로 분리된 경우 matchmaker에 맞게 분리 필요
    public class MatchmakerReceiver(
        IMatchQueueService queueService,
        Health.HealthClient healthClient,
        MatchService.MatchServiceClient matchClient,
        ILogger<MatchmakerReceiver> logger) : BackgroundService
    {
        public readonly string _gatewayId = $"{Guid.NewGuid().ToString()}";


        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            queueService.SetMatchMakerClientID(_gatewayId);
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var call = matchClient.SubscribeGatewaySession(cancellationToken: stoppingToken);

                    // 1. 송신 루프: 3초 주기로 Heartbeat Envelope 발송
                    var heartbeatTask = Task.Run(async () =>
                    {
                        while (!stoppingToken.IsCancellationRequested)
                        {
                            await call.RequestStream.WriteAsync(new GatewayToMatchMakerMessage
                            {
                                GatewayId = _gatewayId,
                                Heartbeat = new GatewayHeartbeat { Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }
                            }, stoppingToken);

                            await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
                        }
                    }, stoppingToken);

                    // 2. 수신 루프: MatchMaker로부터 Push되는 Envelope 메시지 처리
                    await foreach (var msg in call.ResponseStream.ReadAllAsync(stoppingToken))
                    {
                        switch (msg.PayloadCase)
                        {
                            case MatchMakerToGatewayMessage.PayloadOneofCase.MatchFound:
                                var noti = msg.MatchFound;
                                logger.LogInformation("[Gateway] 매칭 성사 수신: Ticket={TicketId}, Player={PlayerId}, Room={Ip}:{Port}",
                                    noti.MatchTicketId, noti.PlayerId, noti.RoomIp, noti.RoomPort);

                                // 해당 유저(Unity 클라이언트 등)에게 게임 서버 접속 주소 전달
                                bool dispatched = DispatchToClient(noti);

                                //// 처리 결과를 담아 ACK 발송
                                //await call.RequestStream.WriteAsync(new GatewayToMatchMakerMessage
                                //{
                                //    GatewayId = _gatewayId,
                                //    Ack = new GatewayNotificationAck
                                //    {
                                //        MatchTicketId = noti.MatchTicketId,
                                //        IsHandled = dispatched
                                //    }
                                //}, stoppingToken);
                                break;
                        }
                    }

                    await heartbeatTask;
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "[Gateway] MatchMaker 스트림 세션 유실. 3초 후 재연결 시도.");
                    await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
                }
            }
        }

        private bool DispatchToClient(MatchFindNotification noti)
        {
            // Gateway 메모리에 상주 중인 클라이언트 소켓 세션으로 패킷 포워딩
            var ts = TypedPacketSession.Find(noti.Playersessionid);
            GatewayClientSession gs = ts as GatewayClientSession;
            if (null == gs|| null == gs.curQueueMatch || noti.MatchTicketId != gs.curQueueMatch.ticket) return false;

            MatchingFindNotificaiton tossmsg = new MatchingFindNotificaiton();
            tossmsg.room_ip = noti.RoomIp;
            tossmsg.room_port = noti.RoomPort;
            tossmsg.room_token = noti.RoomToken;
            gs.SendResponse(tossmsg, (int)PacketType.MatchingFindNotification);

            return true;
        }
    }
}
