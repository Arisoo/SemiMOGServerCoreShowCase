using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Server.Network.GRPC.MatchMakers;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TCPIPFrontServer.MatchMaker
{
    public interface IMatchQueueManager
    {
        Task<(bool Success, int ercode, string ticketid)> RequestQueueMatchAsync(
            long playerId,
            long playersessionid,
            int gameMode,
            string? matchTicketId = null,
            CancellationToken ct = default);
        IMatchMakerSession GetSession(GameMode mode);
    }

    public class MatchQueueManager : BackgroundService, IMatchQueueManager
    {
        private readonly ConcurrentDictionary<GameMode, IMatchMakerSession> _sessions = new();
        private readonly MatchMakerClusterOptions _options;
        private readonly ILoggerFactory _loggerFactory;
        private readonly HttpMessageHandler _httpHandler;
        private readonly ILogger<MatchQueueManager> _logger;

        public MatchQueueManager(
            IOptions<MatchMakerClusterOptions> options,
            HttpMessageHandler httpHandler,
            ILoggerFactory loggerFactory,
            ILogger<MatchQueueManager> logger)
        {
            _options = options.Value;
            _httpHandler = httpHandler;
            _loggerFactory = loggerFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // 1. 모드별 MatchMaker 세션 생성 및 바인딩
            foreach (var endpoint in _options.Endpoints)
            {
                var session = new MatchMakerSession(endpoint, _httpHandler, _loggerFactory);
                if (_sessions.TryAdd(endpoint.Mode, session))
                {
                    await session.StartAsync(stoppingToken);
                }
            }

            // 2. 프로세스 종료 대기
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }

        public override async Task StopAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Stopping all MatchMaker sessions...");
            foreach (var session in _sessions.Values)
            {
                await session.StopAsync(cancellationToken);
                await session.DisposeAsync();
            }
            await base.StopAsync(cancellationToken);
        }

        // --- 라우팅 송신 인터페이스 ---
        public IMatchMakerSession GetSession(GameMode mode)
        {
            if (_sessions.TryGetValue(mode, out var session))
            {
                return session;
            }
            throw new InvalidOperationException($"No MatchMaker session found for mode: {mode}");
        }

        public async Task<(bool Success, int ercode, string ticketid)> RequestQueueMatchAsync(long playerId, long playersessionid, int gameMode, string? matchTicketId = null, CancellationToken ct = default)
        {
            return await GetSession((GameMode)gameMode).RequestQueueMatchAsync(playerId, playersessionid, gameMode, matchTicketId, ct);
        }

    }
}
