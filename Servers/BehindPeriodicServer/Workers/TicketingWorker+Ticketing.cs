using ServerCommon.CacheMediator;
using StackExchange.Redis;

namespace BehindPeriodicServer.Workers
{
    public partial class TicketingWorker : BackgroundService
    {
        private async Task IssueTicketsLoop(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
            while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
            {                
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
                        var processedTokens = new List<RedisValue>();
                        foreach (var member in candidates)
                        {
                            // 슬롯 선차감 (동시성 방어)
                            if (Interlocked.Decrement(ref _availableSlots) < 0)
                            {
                                Interlocked.Increment(ref _availableSlots); // 복구
                                break; // 잔여 슬롯 없음 -> 중단
                            }

                            // 3. Token-Redis에 contentsticket 생성 및 승급 반영
                            // ① Token - Redis 세션 갱신(isCreatedContentsToken = true)
                            // ② RecentTicketingKey 우편함 키 등록(TTL 30초)
                            bool issued = await GrantContentsTicketAsync(member.ToString());
                            if (!issued)
                            {
                                // 발급 실패(만료된 세션 등) 시 슬롯 복구
                                Interlocked.Increment(ref _availableSlots);
                            }
                            // 성공하든 실패(유령)하든 대기열에서는 제거 대상
                            processedTokens.Add(member);
                        }

                        // ③ 선형화 지점: 대기열에서 일괄 제거 (네트워크 RTT 대폭 절감)
                        if (processedTokens.Count > 0)
                        {
                            var removeArray = processedTokens.ToArray();
                            await waitingDb.SortedSetRemoveAsync(TokenManager.WaitingZSetKey, removeArray);
                            await waitingDb.SortedSetRemoveAsync(TokenManager.ExpireZSetKey, removeArray);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "티켓 발급 작업 중 예외 발생");
                }
            }
        }

        private async Task<bool> GrantContentsTicketAsync(string loginToken)
        {
            long accidx = TokenManager.ExtractAccidx(loginToken);
            var tokenDb = ShardedRedisManager.GetLoginTokenRedis(accidx);
            var waitingDb = ShardedRedisManager.GetIssueWaitingRedis(accidx);

            // ① Token - Redis 세션 갱신(isCreatedContentsToken = true)
            string tokenKey = $"{TokenManager.TokenKeyPrefix}{loginToken}";
            RedisValue sessionJson = await tokenDb.StringGetAsync(tokenKey);
            if (sessionJson.IsNullOrEmpty)
                return false;

            var sessionNode = Newtonsoft.Json.JsonConvert.DeserializeObject<AccountSessionNode>(sessionJson.ToString());
            if (sessionNode == null || sessionNode.limitDT <= DateTime.UtcNow)
                return false;

            // 신규 ContentsToken 생성 (Int64 양수 난수)
            long newContentsTicket = TokenManager.GenerateSecureInt64();
            var now = DateTime.UtcNow;

            sessionNode.isCreatedContentsToken = true;
            sessionNode.contentsToken = newContentsTicket;
            sessionNode.limitDT = now.AddSeconds(TokenManager.tokenlimit_sec);

            // TokenKey 업데이트
            await tokenDb.StringSetAsync(tokenKey, Newtonsoft.Json.JsonConvert.SerializeObject(sessionNode), expiry: TimeSpan.FromSeconds(TokenManager.tokenlimit_sec * 2));

            // ActiveIndex ZSET에 등록
            long nowEpochMs = DateTimeOffset.UtcNow.AddSeconds(TokenManager.tokenlimit_sec).ToUnixTimeMilliseconds();
            await tokenDb.SortedSetAddAsync(TokenManager.ActiveZSetKey, loginToken, nowEpochMs);

            // ② RecentTicketingKey 우편함 키 등록
            // 컨텐츠 서비스는 로그인토큰+티켓 이중 검증이기에 토큰이 키값이 아니어도 됨
            string rtKey = $"{TokenManager.RecentTicketingKeyPrefix}{loginToken}";
            await waitingDb.StringSetAsync(rtKey, newContentsTicket.ToString(), expiry: TimeSpan.FromSeconds(TokenManager.tokenlimit_sec * 2));

            return true;
        }
    }
}
