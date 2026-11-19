using Newtonsoft.Json;
using ServerCommon.DTO;
using ServerCommon.Exceptions;
using StackExchange.Redis;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon.CacheMediator
{
    public static partial class TokenManager
    {
        private const long WaitNumber_Rand_Min = 10;
        private static void makeWaitingResponse(long realnumber, long prevwaitnumber, ContentsTicketResponse response)
        {
            response.bwaiting = true;
            // todo 빈자리가 일정비율 이하일때만 대기열 ui 표시하게 한다.
            response.bshowwaitnumber = true;
            if (0 < prevwaitnumber)
            {
                response.waitnumber = Math.Min(prevwaitnumber, realnumber);
            }
            else response.waitnumber = WaitNumber_Rand_Min > realnumber ? Random.Shared.Next(2, 11) : realnumber;

            // 대기열 번호에 따른 동적 백오프(Dynamic Backoff) 주기 제어
            if (3 > response.waitnumber)
            {
                response.nextreq_delay_ms = 500;
            }
            else if (11 > response.waitnumber)
            {
                response.nextreq_delay_ms = 1000;
            }
            else if (100 > response.waitnumber)
            {
                response.nextreq_delay_ms = 2000;
            }
            else if (500 > response.waitnumber)
            {
                response.nextreq_delay_ms = 5000;
            }
            else
            {
                response.nextreq_delay_ms = 8000;
            }

        }

        public static async Task<ContentsTicketResponse> IssueContentsTicket(AccountSessionNode asnode, long prevwaitnumber)
        {
            ContentsTicketResponse response = new();

            try
            {
                // 여기서 타임아웃이 발생했다고 loginToken, 대기열, ActiveZSet 등에서 제거해선 안된다!!!

                var logintokendb = ShardedRedisManager.GetLoginTokenRedis(asnode.accidx);
                var queueDb = ShardedRedisManager.GetIssueWaitingRedis(asnode.accidx);

                // 성능개선 이 부분을 LoginTokenRedis 거치지 않게 하려면, 발급시 IssueWaitingRedis 에 token 키로 발급기록을 캐싱한다.
                // 1. [티켓 발급 여부 우선 확인] - 이미 발급받았는지 검사 (새로고침/재호출 대비)
                string tokenKey = $"{TokenKeyPrefix}{asnode.loginToken}";
                var sessionData = await logintokendb.StringGetAsync(tokenKey);
                if (!sessionData.HasValue)
                    throw new SessionExpireException();

                var node = JsonConvert.DeserializeObject<AccountSessionNode>(sessionData.ToString());
                if (node.isCreatedContentsToken)
                {
                    // 이미 발급 완료된 유저
                    response.contentsticket = node.contentsToken;
                    response.bwaiting = false;

                    // 대기열 및 만료셋에서 확실하게 제거 (정리)                    
                    await Task.WhenAll(
                        queueDb.SortedSetRemoveAsync(WaitingZSetKey, asnode.accidx),
                        queueDb.SortedSetRemoveAsync(ExpireZSetKey, asnode.accidx)
                        );

                    return response;
                }

                // 2. [대기열 순번 확인]
                var rank = await queueDb.SortedSetRankAsync(WaitingZSetKey, asnode.accidx);

                if (rank.HasValue)
                {
                    // 2-A. 아직 큐에서 대기 중
                    makeWaitingResponse(rank.Value + 1, prevwaitnumber, response);
                }
                else
                {
                    // 2-B. 큐에 없는데 토큰도 아직 발급 안 됨 -> "워커가 발급 처리 중"이거나 "처음 온 유저"

                    if (0 < prevwaitnumber)
                    {
                        // 이전에 번호를 받았던 유저라면 현재 워커가 '발급 처리 중(Pending)'인 찰나의 순간임!
                        makeWaitingResponse(1, 0, response);
                    }
                    else
                    {
                        // 최초 진입 유저: ZSET 는 낮은게 앞으로 옴, 현재시각은 계속 커지니, REV 안해도 됨
                        var nowScore = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                        // 대기열은 스코어값이 갱신되면 안된다.
                        await queueDb.SortedSetAddAsync(WaitingZSetKey, asnode.accidx, nowScore, When.NotExists);
                        var newRank = await queueDb.SortedSetRankAsync(WaitingZSetKey, asnode.accidx);
                        makeWaitingResponse(newRank.HasValue ? newRank.Value + 1 : 1, prevwaitnumber, response);
                    }
                }

                // 3. [하트비트 갱신] 대기 중인 유저만 갱신
                if (response.bwaiting)
                {
                    // 0 < score < 체크시각 에 해당되는 노드를 제거하기 때문에
                    //  갱신시 현재시각보다 크게 해야함
                    await queueDb.SortedSetAddAsync(ExpireZSetKey, asnode.accidx,
                        DateTimeOffset.UtcNow.AddSeconds(tokenlimit_sec).ToUnixTimeMilliseconds());
                }
            }
            catch (SessionExpireException ex)
            {
                throw;
            }
            catch (Exception ex)
            {
                // [수정] 인프라 일시 오류 시 1로 초기화하지 않고, '이전 순번'을 유지시킴!
                // (이전 번호가 없던 신규 유저는 안전하게 임의의 대기 순번을 줌)
                long fallbackNumber = prevwaitnumber > 0 ? prevwaitnumber : WaitNumber_Rand_Min;
                makeWaitingResponse(fallbackNumber, prevwaitnumber, response);
            }

            return response;
        }


    }
}
