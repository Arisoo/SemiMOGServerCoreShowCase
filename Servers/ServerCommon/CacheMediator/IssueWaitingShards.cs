using Microsoft.Extensions.Logging;
using ServerCommon.DBMediator.Models;
using StackExchange.Redis;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon.CacheMediator
{
    public static partial class IssueWaitingShards
    {
        private static Timer? _healthCheckTimer;
        private static Microsoft.Extensions.Logging.ILogger CommonLogger;

        // 
        /// <summary>
        /// LoginToken/ContensTicket 토큰 레디스 그룹 
        /// </summary>
        public static readonly ConcurrentDictionary<long, ConnectionMultiplexer> issuewaitingshards = new();
        public static IEnumerable<IDatabase> GetAllDbs() => issuewaitingshards.Select(c => c.Value.GetDatabase());

        public static async Task InitializeAsync(Microsoft.Extensions.Logging.ILogger aCommonLogger, IReadOnlyList<IRedisDBInfoReadOnly> logintokenredis_Dblists)
        {
            CommonLogger = aCommonLogger;

            foreach (var redisInfo in logintokenredis_Dblists)
            {
                var shardIdx = redisInfo.shardid;
                try
                {
                    var multiplexer = await ConnectionMultiplexer.ConnectAsync(redisInfo.connectionstring);

                    // StackExchange.Redis 내부 이벤트 연결 (모니터링용)
                    multiplexer.ConnectionFailed += (sender, e) => {
                        CommonLogger.LogError($"[ERR] IssueWaitingShards {shardIdx} 연결 실패! 사유: {e.FailureType}");
                    };
                    multiplexer.ConnectionRestored += (sender, e) => {
                        CommonLogger.LogError($"[INFO] IssueWaitingShards {shardIdx} 연결 복구 완료!");
                    };

                    issuewaitingshards.TryAdd(shardIdx, multiplexer);
                }
                catch (Exception ex)
                {
                    CommonLogger.LogError($"[CRITICAL] IssueWaitingShards {shardIdx} 초기 연결 실패: {ex.Message}");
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
            foreach (var shard in issuewaitingshards)
            {
                long shardIdx = shard.Key;
                ConnectionMultiplexer multiplexer = shard.Value;

                // 1차 체크: 라이브러리가 판단한 연결 여부
                if (!multiplexer.IsConnected)
                {
                    CommonLogger.LogError($"[WARNING] IssueWaitingShards {shardIdx} 현재 연결 끊김 상태 (재연결 시도 중...)");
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
                        CommonLogger.LogError($"[WARNING] IssueWaitingShards {shardIdx} 지연 발생! RTT: {rtt.TotalMilliseconds}ms");
                    }
                }
                catch (Exception ex)
                {
                    CommonLogger.LogError($"[ERR] IssueWaitingShards {shardIdx} Ping 실패 (명령어 처리 불가): {ex.Message}");
                }
            }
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

            throw new InvalidOperationException($"IssueWaitingShards {shardIdx} 인스턴스가 존재하지 않거나 초기화되지 않았습니다.");
        }
    }
}
