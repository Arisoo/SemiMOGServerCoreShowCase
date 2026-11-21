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

                    foreach (var tokenDb in ShardedRedisManager.GetAllTokenDbs())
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

        // 26-11-21 loginToken 기반으로 재작성
        /*
        /// <summary>
        /// 0.1초마다 대기열 순번 유저에게 contentsticket 발급
        /// </summary>
        private async Task IssueTicketsLoop(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
            while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
            {
                //Console.WriteLine("aaa");
                // AggregateActiveUsersLoop task 에서도 경쟁하니, 빠른 인터락으로 동기화
                long currentSlots = Interlocked.Read(ref _availableSlots);
                if (currentSlots <= 0)
                    continue;

                try
                {
                    foreach (var waitingDb in ShardedRedisManager.GetAllWaitingDbs())
                    {
                        // 앞 노드에서 다 발급을 해버렸을 수도 있기에
                        currentSlots = Interlocked.Read(ref _availableSlots);
                        if (currentSlots <= 0) break;


                        // 1. 대기열 하트비트가 끊긴 고스트 유저 사전 정리
                        long ghostThreshold = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                        RedisValue[] ghosts = await waitingDb.SortedSetRangeByScoreAsync(TokenManager.ExpireZSetKey, 0, ghostThreshold);
                        if (ghosts.Length > 0)
                        {
                            await waitingDb.SortedSetRemoveAsync(TokenManager.WaitingZSetKey, ghosts);
                            await waitingDb.SortedSetRemoveAsync(TokenManager.ExpireZSetKey, ghosts);
                        }

                        // 2. 대기열 상위 대상 추출 (가용 슬롯만큼)
                        long fetchBatchCount = Math.Min(currentSlots, 50); // 한 번에 최대 50건 발급
                        var candidates = await waitingDb.SortedSetRangeByRankAsync(TokenManager.WaitingZSetKey, 0, fetchBatchCount - 1);

                        foreach (var member in candidates)
                        {
                            if (!long.TryParse(member, out long accidx))
                                continue;

                            // 대기열에서 대상 Pop
                            await waitingDb.SortedSetRemoveAsync(TokenManager.WaitingZSetKey, member);
                            await waitingDb.SortedSetRemoveAsync(TokenManager.ExpireZSetKey, member);

                            // 3. Token-Redis에 contentsticket 생성 및 승급 반영
                            bool issued = await GrantContentsTicketAsync(accidx);
                            if (issued)
                            {
                                Interlocked.Decrement(ref _availableSlots);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "티켓 발급 작업 중 예외 발생");
                }
            }
        }

        private async Task<bool> GrantContentsTicketAsync(long accidx)
        {
            var tokenDb = ShardedRedisManager.GetLoginTokenRedis(accidx);
            var waitingDb = ShardedRedisManager.GetIssueWaitingRedis(accidx);

            // 이 찰나에 로그인으로 밀어내기 했다면?
            //  새 로그인토큰에 티켓이 발급된다.
            //  티켓이 발급되던 찰나에 새로그인을 했다면? 대기열 진입안하고 티켓이 발급되는건
            //  어느정도 감안할만하다.
            //  이 조차도 허용하지 않으려면 멤버키가 로그인토큰이 되어야 함
            string accountKey = $"{TokenManager.AccountKeyPrefix}{accidx}";
            RedisValue loginToken = await tokenDb.StringGetAsync(accountKey);
            if (loginToken.IsNullOrEmpty)
                return false;

            string tokenKey = $"{TokenManager.TokenKeyPrefix}{loginToken}";
            RedisValue sessionJson = await tokenDb.StringGetAsync(tokenKey);
            if (sessionJson.IsNullOrEmpty)
                return false;

            var sessionNode = JsonSerializer.Deserialize<AccountSessionNode>(sessionJson!);
            if (sessionNode == null)
                return false;

            // 신규 ContentsToken 생성 (Int64 양수 난수)
            long newContentsTicket = TokenManager.GenerateSecureInt64();
            var now = DateTime.UtcNow;

            sessionNode.isCreatedContentsToken = true;
            sessionNode.contentsToken = newContentsTicket;
            sessionNode.limitDT = now.AddSeconds(TokenManager.tokenlimit_sec);

            // TokenKey 업데이트
            await tokenDb.StringSetAsync(tokenKey, JsonSerializer.Serialize(sessionNode), expiry: TimeSpan.FromSeconds(TokenManager.tokenlimit_sec*2));

            // ActiveIndex ZSET에 등록
            long nowEpochMs = DateTimeOffset.UtcNow.AddSeconds(TokenManager.tokenlimit_sec).ToUnixTimeMilliseconds();
            await tokenDb.SortedSetAddAsync(TokenManager.ActiveZSetKey, accidx.ToString(), nowEpochMs);

            // 컨텐츠 서비스는 로그인토큰+티켓 이중 검증이기에 토큰이 키값이 아니어도 됨
            string rtKey = $"{TokenManager.RecentTicketingKeyPrefix}{accidx}";
            await waitingDb.StringSetAsync(rtKey, newContentsTicket.ToString(), expiry: TimeSpan.FromSeconds(TokenManager.tokenlimit_sec * 2));

            return true;
        }
        */
    }
}