using Common;
using Common.DTO;
using Common.DTO.GatewayServer;
using Grpc.Core;
using Grpc.Health.V1;
using Grpc.Net.Client;
using Microsoft.Extensions.Logging;
using Server.Network.Grpc;
using Server.Network.GRPC.MatchMakers;
using Server.SocketEngine.ClientSessions;
using static Grpc.Health.V1.Health;


namespace TCPIPFrontServer.MatchMaker
{

    public interface IMatchMakerSession : IAsyncDisposable
    {
        GameMode Mode { get; }
        string ServerId { get; }
        bool IsConnected { get; }

        Task<(bool Success, int ercode, string ticketid)> RequestQueueMatchAsync(
            long playerId,
            long playersessionid,
            int gameMode,
            string? matchTicketId = null,
            CancellationToken ct = default);

        Task StartAsync(CancellationToken ct);
        Task StopAsync(CancellationToken ct);

        // 외부(Program.cs 또는 Worker)에서 GatewayId를 주입할 수 있는 통로
        string? MatchMakerClientID { get; set; }
        void SetMatchMakerClientID(string id);
    }

    public class MatchMakerSession : IMatchMakerSession
    {
        private readonly MatchMakerEndpointConfig _config;
        private readonly ILogger _logger;
        private readonly GrpcChannel _channel;

        // 멀티스레드 환경에서 안전하게 참조되도록 volatile 적용
        private volatile string? _MatchMakerClientID;
        public string? MatchMakerClientID
        {
            get => _MatchMakerClientID;
            set => _MatchMakerClientID = value;
        }
        // 2. 명시적인 Set 메서드 방식 지원
        public void SetMatchMakerClientID(string id)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            _MatchMakerClientID = id;
            _logger.LogInformation("[MatchMakerClient] MatchQueueService에 MatchMakerClientID 설정 완료: {MatchMakerClientID}", id);
        }

        // 1:1로 결합된 gRPC 클라이언트들
        public Health.HealthClient HealthClient { get; }
        public MatchService.MatchServiceClient MatchClient { get; }

        private CancellationTokenSource? _sessionCts;
        private Task? _receiverTask;

        public GameMode Mode => _config.Mode;
        public string ServerId => _config.ServerId;
        public bool IsConnected { get; private set; }

        public MatchMakerSession(MatchMakerEndpointConfig config, HttpMessageHandler httpHandler, ILoggerFactory loggerFactory)
        {
            _config = config;
            _logger = loggerFactory.CreateLogger($"MatchMakerSession[{config.ServerId}:{config.Mode}]");

            // 각 MatchMaker별 독립적인 GrpcChannel 생성
            _channel = GrpcChannel.ForAddress(config.Address, new GrpcChannelOptions
            {
                HttpHandler = httpHandler,
                DisposeHttpClient = true
            });

            HealthClient = new Health.HealthClient(_channel);
            MatchClient = new MatchService.MatchServiceClient(_channel);
        }

        public Task StartAsync(CancellationToken ct)
        {
            _sessionCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            // 백그라운드 Receiver 루프 시작 (MatchmakerReceiver의 역할 내재화)
            _receiverTask = Task.Run(() => ReceiverLoopAsync(_sessionCts.Token), _sessionCts.Token);
            _logger.LogInformation("MatchMaker session started for {Mode} at {Address}", Mode, _config.Address);
            return Task.CompletedTask;
        }

        private async Task WaitForHealthyAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    // 서버 측에서 AddCheck("RoomMaker", ...)를 작성했더라도, ASP.NET Core의 Grpc.AspNetCore.HealthChecks는 기본적으로 **빈 문자열("", 전체 서버 상태)**에만 매핑되며 "RoomMaker"라는 서비스 키로는 매핑되지 않습니다                
                    var res = await HealthClient.CheckAsync(new HealthCheckRequest { Service = "" }, cancellationToken: ct);
                    if (res.Status == HealthCheckResponse.Types.ServingStatus.Serving)
                        return;
                }
                catch (RpcException ex)
                {
                    _logger.LogWarning("[Room] RoomMaker 헬스체크 실패({Status}). 2초 후 재시도", ex.StatusCode);
                }
                await Task.Delay(TimeSpan.FromSeconds(2), ct);
            }
        }

        // --- Receiver 계층 (MatchMaker 수신 스트림 및 세션 유지) ---
        private async Task ReceiverLoopAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    // Step 1: Health Check 통과 대기
                    _logger.LogInformation("[Room] RoomMaker Health Checking...");
                    await WaitForHealthyAsync(ct);
                    _logger.LogInformation("[Room] RoomMaker Healthy 확인 완료. 스트림 세션 등록 시작.");

                    // AddGrpcClient
                    using var call = MatchClient.SubscribeGatewaySession(cancellationToken: ct);

                    IsConnected = true;
                    _logger.LogInformation("Connected and listening notifications from {ServerId}", ServerId);

                    // 1. 송신 루프: 3초 주기로 Heartbeat Envelope 발송
                    var heartbeatTask = Task.Run(async () =>
                    {
                        while (!ct.IsCancellationRequested)
                        {
                            await call.RequestStream.WriteAsync(new GatewayToMatchMakerMessage
                            {
                                GatewayId = MatchMakerClientID,
                                Heartbeat = new GatewayHeartbeat { Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() }
                            }, ct);

                            await Task.Delay(TimeSpan.FromSeconds(3), ct);
                        }
                    }, ct);

                    // 2. 수신 루프: MatchMaker로부터 Push되는 Envelope 메시지 처리
                    await foreach (var msg in call.ResponseStream.ReadAllAsync(ct))
                    {
                        switch (msg.PayloadCase)
                        {
                            case MatchMakerToGatewayMessage.PayloadOneofCase.MatchFound:
                                var noti = msg.MatchFound;
                                _logger.LogInformation("[Gateway] 매칭 성사 수신: Ticket={TicketId}, Player={PlayerId}, Room={Ip}:{Port}, RoomToken={token}",
                                    noti.MatchTicketId, noti.PlayerId, noti.RoomIp, noti.RoomPort, noti.RoomToken);

                                // 해당 유저(Unity 클라이언트 등)에게 게임 서버 접속 주소 전달
                                bool dispatched = OnMatchFound(noti);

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
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    IsConnected = false;
                    _logger.LogError(ex, "Connection lost with {ServerId}. Reconnecting in 3 seconds...", ServerId);
                    await Task.Delay(3000, ct);
                }
            }
        }

        private bool OnMatchFound(MatchFindNotification noti)
        {
            // Gateway 메모리에 상주 중인 클라이언트 소켓 세션으로 패킷 포워딩
            var ts = TypedStringSession.Find(noti.Playersessionid);
            GatewayClientSession? gs = ts as GatewayClientSession;
            if (null == gs || null == gs.curQueueMatch || noti.MatchTicketId != gs.curQueueMatch.ticket) return false;

            MatchingTicketNotification tossmsg = new MatchingTicketNotification();
            tossmsg.room_ip = noti.RoomIp;
            tossmsg.room_port = noti.RoomPort;
            tossmsg.room_token = noti.RoomToken;
            gs.SendResponse(tossmsg, (int)PacketType.MatchingFindNotification);

            return true;
        }

        public async Task<(bool Success, int ercode, string ticketid)> RequestQueueMatchAsync(
            long playerId,
            long playersessionid,
            int gameMode,
            string? matchTicketId = null,
            CancellationToken ct = default)
        {
            // 3. GatewayId 미설정 상태에서 호출 방어
            var currentGatewayId = _MatchMakerClientID;
            if (string.IsNullOrEmpty(currentGatewayId))
            {
                _logger.LogError("[MatchMakerClient] MatchMakerClientId가 설정되지 않아 QueueMatch를 진행할 수 없습니다.");
                throw new InvalidOperationException("MatchMakerClientId가 초기화되지 않았습니다. SetMatchMakerClientID()를 먼저 호출하세요.");
            }

            var ticketId = matchTicketId ?? $"tkt_{Guid.NewGuid():N}";

            var request = new QueueMatchRequest
            {
                MatchTicketId = ticketId,
                GatewayId = currentGatewayId,
                PlayerId = playerId,
                Playersessionid = playersessionid,
                GameMode = gameMode
            };

            try
            {
                var deadline = DateTime.UtcNow.AddSeconds(3);

                _logger.LogInformation("[MatchMakerClient] MatchMaker로 QueueMatch 요청. Ticket: {TicketId}, MatchMakerClient: {MatchMakerClientId}",
                    ticketId, currentGatewayId);

                var response = await MatchClient.QueueMatchAsync(
                    request,
                    deadline: deadline,
                    cancellationToken: ct);

                return (response.IsQueued, response.Errorcode, ticketId);
            }
            catch (RpcException ex)
            {
                _logger.LogError(ex, "[MatchMakerClient] QueueMatch gRPC 실패 (Code: {Code})", ex.StatusCode);
                return (false, (int)ErrorCode.InternalError, string.Empty);
            }
        }

        public async Task StopAsync(CancellationToken ct)
        {
            if (_sessionCts != null)
            {
                await _sessionCts.CancelAsync();
                if (_receiverTask != null)
                {
                    await Task.WhenAny(_receiverTask, Task.Delay(Timeout.Infinite, ct));
                }
            }
            IsConnected = false;
        }

        public async ValueTask DisposeAsync()
        {
            _sessionCts?.Dispose();
            _channel.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}