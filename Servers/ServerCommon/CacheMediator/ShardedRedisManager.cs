using Microsoft.Extensions.Logging;
using StackExchange.Redis;
using System.Collections.Concurrent;

namespace ServerCommon.CacheMediator
{
    /// <summary>
    /// redis shard 는 account_prob_db shard 갯수와 꼭 일치 하지 않아도 된다.
    ///     redis는 cache 이기에 
    ///     단 redis shard를 서비스중에 실시간으로 삭제/추가해서는 안된다.
    /// </summary>
    public static partial class RedisContext
    {        
        #region 키네임

        /// <summary>
        /// user/account session primary info
        ///     저장위치 - logintokenshards
        ///     Redis 내부 TTL 을 사용
        ///         안하는게 좋을까?
        /// </summary>
        public const string TokenKeyPrefix = "AccountSession:Token:";

        /// <summary>
        /// update/add/delete in only login !
        ///     저장위치 - logintokenshards
        ///     로그인으로 기존 TokenKey,ActiveZSet 에서 제거하기 위함
        ///     좀더 깔끔하게 제거하려면 accidx, list 형태를 취하는게 좋지만,
        /// </summary>
        public const string AccountKeyPrefix = "AccountSession:Account:";

        /// <summary>
        /// 대기열 큐
        ///     accidx, score
        ///     계정에 대한 대기열 키값은 로그인 후부턴 accidx 가 됨
        /// </summary>
        public const string WaitingZSetKey = "Queue:WaitingLine";      // 순서 ZSET (Score: 진입 ms)

        /// <summary>
        /// 대기열 타임아웃 처리를 위한
        ///     accidx, score
        ///     새로그인이 발생하면 밀어내야 하기에 accidx
        /// </summary>
        public const string ExpireZSetKey = "Queue:ExpireIndex";

        /// <summary>
        /// 티켓발급 되어 실제 서비스 사용중인 user/account
        ///     loginToken, score[TTL] 형태로
        ///     만료처리 on 백그라운드
        ///         TokenKey 는 TTL 로 자동제거 되기에 더욱더 필요
        ///         loginToken에 대응되는 TokenKey 를 찾은 경우 키만 제거 
        /// </summary>
        public const string ActiveZSetKey = "ContentTicket:ActiveIndex";

        #endregion 키네임

        public const string keysplitter = "@";
        public const int tokenlimit_sec = 60 * 1;


        // 
        /// <summary>
        /// LoginToken/ContensTicket 토큰 레디스 그룹 
        /// </summary>
        public static readonly ConcurrentDictionary<long, ConnectionMultiplexer> logintokenshards = new();
        /// <summary>
        /// 대기열/티켓팅 레디스 그룹
        /// </summary>
        public static readonly ConcurrentDictionary<long, ConnectionMultiplexer> issuewaitingshards = new();
        private static Timer? _healthCheckTimer;
        private static Microsoft.Extensions.Logging.ILogger CommonLogger;

        public static IEnumerable<IDatabase> GetAllTokenDbs() => logintokenshards.Select(c => c.Value.GetDatabase());
        public static IEnumerable<IDatabase> GetAllWaitingDbs() => issuewaitingshards.Select(c => c.Value.GetDatabase());

        /// <summary>
        /// [1] 서버 최초 구동 시 호출: 모든 Redis 그룹과 샤드에 미리 상시 연결을 맺음
        /// </summary>
        public static async Task InitializeAsync(Microsoft.Extensions.Logging.ILogger aCommonLogger)
        {
            CommonLogger = aCommonLogger;

            foreach (var redisInfo in ConfigHolder.logintokenredis_Dblists)
            {
                var shardIdx = redisInfo.shardid;
                try
                {
                    var multiplexer = await ConnectionMultiplexer.ConnectAsync(redisInfo.connectionstring);

                    // StackExchange.Redis 내부 이벤트 연결 (모니터링용)
                    multiplexer.ConnectionFailed += (sender, e) => {
                        CommonLogger.LogError($"[ERR] ServiceToken Redis Shard {shardIdx} 연결 실패! 사유: {e.FailureType}");
                    };
                    multiplexer.ConnectionRestored += (sender, e) => {
                        CommonLogger.LogError($"[INFO] ServiceToken Redis Shard {shardIdx} 연결 복구 완료!");
                    };

                    logintokenshards.TryAdd(shardIdx, multiplexer);
                }
                catch (Exception ex)
                {
                    CommonLogger.LogError($"[CRITICAL] ServiceToken Redis Shard {shardIdx} 초기 연결 실패: {ex.Message}");
                }
            }

            foreach (var redisInfo in ConfigHolder.issuewaitingredis_Dblists)
            {
                //var redisInfo = ConfigHolder.GetLoginTokenRedisDBInfoByShardIdx(shardIdx);
                var shardIdx = redisInfo.shardid;
                try
                {
                    // 상시 연결 생성 및 풀에 등록
                    var multiplexer = await ConnectionMultiplexer.ConnectAsync(redisInfo.connectionstring);

                    // StackExchange.Redis 내부 이벤트 연결 (모니터링용)
                    multiplexer.ConnectionFailed += (sender, e) => {
                        CommonLogger.LogError($"[ERR] Waiting Redis Shard {shardIdx} 연결 실패! 사유: {e.FailureType}");
                    };
                    multiplexer.ConnectionRestored += (sender, e) => {
                        CommonLogger.LogError($"[INFO] Waiting Redis Shard {shardIdx} 연결 복구 완료!");
                    };

                    issuewaitingshards.TryAdd(shardIdx, multiplexer);
                }
                catch (Exception ex)
                {
                    CommonLogger.LogError($"[CRITICAL] Waiting Redis Shard {shardIdx} 초기 연결 실패: {ex.Message}");
                }
            }


            // [2] 헬스체크 타이머 가동 (30초마다 작동)
            _healthCheckTimer = new Timer(ExecuteHealthCheck, null, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5));
        }

        /// <summary>
        /// [2] 주기적 헬스체크 (Ping)
        /// </summary>
        private static void ExecuteHealthCheck(object? state)
        {
            foreach (var shard in logintokenshards)
            {
                long shardIdx = shard.Key;
                ConnectionMultiplexer multiplexer = shard.Value;

                // 1차 체크: 라이브러리가 판단한 연결 여부
                if (!multiplexer.IsConnected)
                {
                    CommonLogger.LogError($"[WARNING] Redis Shard {shardIdx} 현재 연결 끊김 상태 (재연결 시도 중...)");
                    continue;
                }

                try
                {
                    // 2차 체크: 실제 Redis 서버에 가벼운 Ping 명령어를 날려 응답 시간(RTT) 확인
                    var db = multiplexer.GetDatabase();
                    TimeSpan rtt = db.Ping();

                    // 지연 시간이 너무 늘어지면 경고 로그 (지표 모니터링용)
                    if (rtt.TotalMilliseconds > 200)
                    {
                        CommonLogger.LogError($"[WARNING] Redis Shard {shardIdx} 지연 발생! RTT: {rtt.TotalMilliseconds}ms");
                    }
                }
                catch (Exception ex)
                {
                    CommonLogger.LogError($"[ERR] Redis Shard {shardIdx} Ping 실패 (명령어 처리 불가): {ex.Message}");
                }
            }
        }

        /// <summary>
        /// 계정이 소속 분산될 로그인/컨텐츠/서비스 토큰 레디스를 얻어낸다.
        /// </summary>
        /// <param name="accidx"></param>
        /// <returns>실제 쿼리가 가능한 레디스 연결</returns>
        /// <exception cref="InvalidOperationException"></exception>
        public static IDatabase GetLoginTokenRedis(long accidx)
        {
            var redisinfo = ConfigHolder.GetLoginTokenRedisDBInfo(accidx);
            var shardIdx = redisinfo.shardid;

            if (logintokenshards.TryGetValue(shardIdx, out var multiplexer))
            {
                // 이 GetDatabase()는 내부적으로 가벼운 구조체만 반환하므로 오버헤드가 제로입니다.
                return multiplexer.GetDatabase();
            }

            throw new InvalidOperationException($"ServiceToken Redis Shard {shardIdx} 인스턴스가 존재하지 않거나 초기화되지 않았습니다.");
        }

        /// <summary>
        /// 계정이 소속 분산될 대기열 레디스를 얻어낸다.
        /// </summary>
        /// <param name="accidx"></param>
        /// <returns>실제 쿼리가 가능한 레디스 연결</returns>
        /// <exception cref="InvalidOperationException"></exception>
        public static IDatabase GetIssueWaitingRedis(long accidx)
        {
            var redisinfo = ConfigHolder.GetIssueWaitingRedisDBInfo(accidx);
            var shardIdx = redisinfo.shardid;

            if (issuewaitingshards.TryGetValue(shardIdx, out var multiplexer))
            {
                // 이 GetDatabase()는 내부적으로 가벼운 구조체만 반환하므로 오버헤드가 제로입니다.
                return multiplexer.GetDatabase();
            }

            throw new InvalidOperationException($"Waiting Redis Shard {shardIdx} 인스턴스가 존재하지 않거나 초기화되지 않았습니다.");
        }

    }
}