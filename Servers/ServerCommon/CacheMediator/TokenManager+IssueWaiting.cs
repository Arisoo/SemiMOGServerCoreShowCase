using Newtonsoft.Json;
using Common.DTO;
using ServerCommon.Exceptions;
using StackExchange.Redis;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;
using static Org.BouncyCastle.Crypto.Engines.SM2Engine;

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

            if (response.waitnumber < WaitNumber_Rand_Min) response.bshowwaitnumber = false;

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

        // 26-11-21 loginToken 기반으로 재작성
        /*
        public static async Task<ContentsTicketResponse> IssueContentsTicket(AccountSessionNode asnode, long prevwaitnumber)
        {
            ContentsTicketResponse response = new();

            try
            {
                // 여기서 타임아웃이 발생했다고 loginToken, 대기열, ActiveZSet 등에서 제거해선 안된다!!!

                //var logintokendb = ShardedRedisManager.GetLoginTokenRedis(asnode.accidx);
                var queueDb = ShardedRedisManager.GetIssueWaitingRedis(asnode.accidx);

                // 성능개선 이 부분을 LoginTokenRedis 거치지 않게 하려면, 발급시 IssueWaitingRedis 에 token 키로 발급기록을 캐싱한다.
                // 1. [티켓 발급 여부 우선 확인] - 이미 발급받았는지 검사 (새로고침/재호출 대비)
                //string tokenKey = $"{TokenKeyPrefix}{asnode.loginToken}";
                //var sessionData = await logintokendb.StringGetAsync(tokenKey);
                //if (!sessionData.HasValue)
                //    throw new SessionExpireException();

                //var node = JsonConvert.DeserializeObject<AccountSessionNode>(sessionData.ToString());
                string rtKey = $"{TokenManager.RecentTicketingKey}{asnode.accidx}";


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
        */

        public static async Task<ContentsTicketResponse> IssueContentsTicket(string loginToken, long accidx, long prevwaitnumber)
        {
            var response = new ContentsTicketResponse();

            try
            {
                // 발급순서
                //  Token-Redis 셋팅
                //  RecentTicketingKeyPrefix 등록
                //  ZSet 에서 제거
                //
                //  요청시 접근 순서는 발급순서 반대로 할것

                var queueDb = ShardedRedisManager.GetIssueWaitingRedis(accidx);

                // 요청 토큰키대기열에 있는가, 잇으면 주고 리턴
                var rank = await queueDb.SortedSetRankAsync(WaitingZSetKey, loginToken);
                if (rank.HasValue)
                {                    
                    
                    makeWaitingResponse(rank.Value + 1, prevwaitnumber, response);
                }
                else
                {
                    // Issue-Redis.RecentTicketingKey 에서 토큰으로 찾는다. 해당 키는 Redis-TTL 기법으로 유지및제거
                    // 진입하려는 찰나 번개같이 다른 세션에서 티켓팅해서 가져가면 어차피 이 요청을 한 세션의 로그인토큰은 만료되었기에 안전!
                    string recentkey = $"{RecentTicketingKeyPrefix}{loginToken}";
                    var contentskey = await queueDb.StringGetAsync(recentkey);
                    if (contentskey.HasValue)
                    {
                        response.bshowwaitnumber = false;
                        response.bwaiting = false;
                        response.contentsticket = long.Parse(contentskey.ToString().Trim());
                        return response;
                    }

                    // 내 토큰으로 컨텐츠 티켓 발급 이미 발급 되었으면 주고 리턴
                    //  이때 처음으로 Token-Redis 에 접근함
                    var logintokendb = ShardedRedisManager.GetLoginTokenRedis(accidx);
                    string tokenKey = $"{TokenKeyPrefix}{loginToken}";
                    var dest = await logintokendb.StringGetAsync(tokenKey);
                    if (!dest.HasValue)
                    {                        
                        // 밀어내기 당했거나, TTL 오버
                        throw new SessionExpireException();
                    }
                    else
                    {
                        var node = Newtonsoft.Json.JsonConvert.DeserializeObject<AccountSessionNode>(dest.ToString());
                        if (null == node || node.limitDT <= DateTime.UtcNow) throw new SessionExpireException();

                        if (node.isCreatedContentsToken)
                        {
                            // 이미 발급된거라 정보만 토스해 주면 된다.                        
                            response.bshowwaitnumber = false;
                            response.bwaiting = false;
                            response.contentsticket = node.contentsToken;
                            return response;
                        }
                    }

                    // 토큰소유자정보 조회 => 다른토큰대기정보가 있으면
                    //  해당 토큰키를 대기열에서 지움
                    //  해당 토큰키의 만료열에서 지움
                    var ownerkey = $"{AccountOwnerKeyPrefix}{accidx}";
                    var ownerinfo = await queueDb.StringGetAsync(ownerkey);
                    if (ownerinfo.HasValue)
                    {
                        var oldToken = ownerinfo.ToString();
                        if(oldToken != loginToken)
                        {
                            // oldToken 관련 정보 제거
                            await queueDb.SortedSetRemoveAsync(WaitingZSetKey, oldToken);
                            await queueDb.SortedSetRemoveAsync(ExpireZSetKey, oldToken);

                            // Token-Redis 에선 login에서 이미 제거되니 불필요
                        }
                    }

                    // 대기열, 만료열, 소유자 등록
                    //  (여기에 2이상이 통과되서 여기 실행되더라도, 다음 문맥에서 마지막만 살아남게 된다.)
                    //  다 대기열에 등록된체 티켓팅이 되어도, 로그인 토큰이 마지막 세션만 살아남아 있어, 앞서 대기열 통과한 세션은 만료 처리됨
                    //  주: 티켓발급기는, 대기열 순서되로 하기에, 중복여부를 판단할 필요 없다. 그냥 대기열 순서되로 발급하면 됨
                    var nowScore = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();                    
                    await queueDb.SortedSetAddAsync(WaitingZSetKey, loginToken, nowScore, When.NotExists);
                    var newRank = await queueDb.SortedSetRankAsync(WaitingZSetKey, loginToken);
                    makeWaitingResponse(newRank.HasValue ? newRank.Value + 1 : 1, prevwaitnumber, response);

                    await queueDb.StringSetAsync(ownerkey, loginToken, TimeSpan.FromHours(2));
                }

                // 3. [하트비트 갱신] 대기 중인 유저만 갱신
                if (response.bwaiting)
                {
                    // 0 < score < 체크시각 에 해당되는 노드를 제거하기 때문에
                    //  갱신시 현재시각보다 크게 해야함
                    await queueDb.SortedSetAddAsync(ExpireZSetKey, loginToken, DateTimeOffset.UtcNow.AddSeconds(tokenlimit_sec).ToUnixTimeMilliseconds());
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
