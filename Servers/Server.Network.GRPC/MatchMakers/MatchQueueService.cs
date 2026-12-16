using Common.DTO;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Server.Network.Grpc;

namespace Server.Network.GRPC.MatchMakers
{

    public interface IMatchQueueService
    {
        // 외부(Program.cs 또는 Worker)에서 GatewayId를 주입할 수 있는 통로
        string? MatchMakerClientID { get; set; }
        void SetMatchMakerClientID(string id);

        Task<(bool Success, int ercode, string ticketid)> RequestQueueMatchAsync(
            long playerId,
            long playersessionid,
            int gameMode,
            string? matchTicketId = null,
            CancellationToken ct = default);
    }

    public class MatchQueueService : IMatchQueueService
    {
        private readonly MatchService.MatchServiceClient _matchClient;
        private readonly ILogger<MatchQueueService> _logger;

        // 멀티스레드 환경에서 안전하게 참조되도록 volatile 적용
        private volatile string? _MatchMakerClientID;

        /*
         * GatewayId 셋팅 코드 요약 Program.cs 에서
         * 
        
        [방법1, program.cs]
            builder.Services.AddSingleton<IMatchQueueService, MatchQueueService>();
            // ... gRPC Client 등록 ...

            var host = builder.Build();

            // [설정 시점] 호스트 빌드 후 동적/정적 ID 세팅
            var gatewayId = $"gtw_{Guid.NewGuid():N}"[..8]; // 혹은 설정 파일에서 로드
            var queueService = host.Services.GetRequiredService<IMatchQueueService>();

            // 프로퍼티 또는 메서드 호출
            queueService.SetGatewayId(gatewayId); 
            // 또는 queueService.GatewayId = gatewayId;

        [방법2, BIDI 구현할 worker : BackgroundService 에서 IMatchQueueService 를 의존성 주입 받아서 처리
        */
        // 프로퍼티 세터 방식 지원
        public string? MatchMakerClientID
        {
            get => _MatchMakerClientID;
            set => _MatchMakerClientID = value;
        }


        public MatchQueueService(
            MatchService.MatchServiceClient matchClient,
            ILogger<MatchQueueService> logger)
        {
            _matchClient = matchClient;
            _logger = logger;
        }

        // 2. 명시적인 Set 메서드 방식 지원
        public void SetMatchMakerClientID(string id)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(id);
            _MatchMakerClientID = id;
            _logger.LogInformation("[MatchMakerClient] MatchQueueService에 MatchMakerClientID 설정 완료: {MatchMakerClientID}", id);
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

                var response = await _matchClient.QueueMatchAsync(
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
    }
}
