using ServerCommon.CacheMediator;

namespace BehindPeriodicServer.Workers
{
    public partial class TicketingWorker : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<TicketingWorker> _logger;

        // globalcache 에서 가져오거나. 일정시간마다 configdb에서 직접 가져온다.
        private const int MaxActiveUsers = 5000;      // 최대 동시 수용 가능 유저 수
     
        private long _availableSlots = 0;

        public TicketingWorker(IServiceScopeFactory scopeFactory, ILogger<TicketingWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // 5초 타이머: 활성 사용자 취합 및 슬롯 계산 태스크
            _ = Task.Run(() => AggregateActiveUsersLoop(stoppingToken), stoppingToken);

            // 0.1초 타이머: 티켓 발급 태스크
            await IssueTicketsLoop(stoppingToken);
        }

        /// <summary>
        /// 5초마다 실제 사용자 수 취합 및 활성 세션 타임아웃 처리
        /// </summary>
        private async Task AggregateActiveUsersLoop(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
            while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
            {
                //Console.WriteLine("ddd");
                try
                {
                    long totalActiveUsers = 0;
                    // TokenManager.ValidLogInTokenAsync 로 만료시각이 연장되니
                    //  현재시각 이하인것들을 지우면 된다.
                    long expiredThreshold = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

                    foreach (var tokenDb in LoginTokenShards.GetAllDbs())
                    {
                        // 1. 타임아웃 유저 ZSET에서 제거
                        //  TokenKeyPrefix 도 찾아 제거할 필요는 없다.
                        //      해당 키는 Redis TTL 에 의해 제거 됨
                        await tokenDb.SortedSetRemoveRangeByScoreAsync(TokenManager.ActiveZSetKey, 0, expiredThreshold);

                        // 2. 현재 활성 유저 수 집계
                        long shardActiveCount = await tokenDb.SortedSetLengthAsync(TokenManager.ActiveZSetKey);
                        totalActiveUsers += shardActiveCount;
                    }

                    // 가용 슬롯 갱신
                    long freeSlots = MaxActiveUsers - totalActiveUsers;
                    Interlocked.Exchange(ref _availableSlots, Math.Max(0, freeSlots));

                    _logger.LogInformation($"[활성 사용자 집계] 현재 활성 유저: {totalActiveUsers} / 가용 슬롯: {_availableSlots}");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "활성 사용자 취합 중 예외 발생");
                }
            }
        }

    }
}