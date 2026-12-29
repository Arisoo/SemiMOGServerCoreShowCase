using Amazon.Runtime.Credentials.Internal;
using Newtonsoft.Json;
using StackExchange.Redis;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace ServerCommon.CacheMediator
{
    public static partial class TokenManager
    {
        #region token-redis 키들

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
        /// 티켓발급 되어 실제 서비스 사용중인 user/account
        ///     저장위치 - logintokenshards
        ///     loginToken, score[TTL] 형태로
        ///     만료처리 on 백그라운드
        ///         TokenKey 는 TTL 로 자동제거 되기에 더욱더 필요
        ///         loginToken에 대응되는 TokenKey 를 제거가 필요하다면~ 찾은 경우 키만 제거 
        /// </summary>
        public const string ActiveZSetKey = "ContentTicket:ActiveIndex";


        #endregion

        #region Issue-Redis 키들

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

        public const string RecentTicketingKeyPrefix = "ContentTicket:Recent:";

        /// <summary>
        /// AccountOwner:{accidx long}
        /// </summary>
        public const string AccountOwnerKeyPrefix = "AccountOwner:";


        #endregion 키네임

        public const string keysplitter = "@";
        public const int tokenlimit_sec = 60 * 1;

        private static long min = 1_000_000_000L;
        private static long max = 9_999_999_999L;

        /// <summary>
        /// stable logger등을 연결해주면 됨
        /// </summary>
        public static Microsoft.Extensions.Logging.ILogger Logger;

        /// <summary>
        /// 서버 내부에서만 사용할 AES 키를 할당해서 넘겨 주면 됨
        ///     loginToken 암복호화에 사용
        /// </summary>
        public static Cryption cryption;

        public static long GenerateSecureInt64()
        {
            Span<byte> bytes = stackalloc byte[8];
            RandomNumberGenerator.Fill(bytes); // 또는 RandomNumberGenerator.GetBytes(bytes)

            // 부호 비트를 지워 항상 양수로 만듦
            long value = BitConverter.ToInt64(bytes) & long.MaxValue;

            return min + (value % (max - min + 1));
        }

        private static string logintokenformat = "{0}" + keysplitter + "{1}";

        public static string GenerateLoginToken(long accidx)
        {
            // todo 서버 자체키로 암호화
            return string.Format(logintokenformat, accidx, Guid.NewGuid().ToString());
        }

        public static long ExtractAccidx(string loginToken)
        {
            // todo 서버 자체키로 복호화
            var entities = loginToken.Split(keysplitter);
            long accidx = long.Parse(entities[0]);
            return accidx;
        }

        static public async Task<AccountSessionNode> LoginWithKickoutAsync(long accidx, long maindbid, long gamedbid)
        {
            AccountSessionNode node = new();
            node.accidx = accidx;
            node.maindbid = maindbid;
            node.gamedbid = gamedbid;
            // 만료 시간 계산, 티켓팅 전까지 TTL은 24시간
            //  중복로그인하지 않고, 대기열에서 지쳐 나간 경우 24시간 안에는 자동 제거 되게
            node.limitDT = DateTime.UtcNow.AddDays(1);
            
            node.loginToken = GenerateLoginToken(accidx);
            string jsonString = JsonConvert.SerializeObject(node);


            var logintokendb = LoginTokenShards.GetLoginTokenRedis(accidx);
            var queueDb = IssueWaitingShards.GetIssueWaitingRedis(accidx);

            // 이 키는 login 이벤트에서만 쓰기/지우기를 한다.
            //  그리고 이 함수를 호출하는 login은 동일 계정에 대해선 일관성(동시에 1개만)을 유지해야 함
            string accountKey = $"{AccountKeyPrefix}{node.accidx}";

            string newTokenKey = $"{TokenKeyPrefix}{node.loginToken}";

            // 1. 기존 캐시 정보들을 무조건 제거

            // 1-1 로그인토큰및 활성목록
            RedisValue oldToken = await logintokendb.StringGetAsync(accountKey);
            if (oldToken.HasValue)
            {
                // 해당값이 유효하던, 만료가 됬던 안됬던 존재하면, 그냥 밀어내기 수행하면 된다!

                string oldTokenKey = $"{TokenKeyPrefix}{oldToken}";
                await logintokendb.KeyDeleteAsync(oldTokenKey);

                var rb = await logintokendb.SortedSetRemoveAsync(ActiveZSetKey, oldToken);
            
                // 대기열에서 oldToken 으로 정리 해준다.
                var tran = queueDb.CreateBatch();

                _ = tran.SortedSetRemoveAsync(WaitingZSetKey, oldToken);
                _ = tran.SortedSetRemoveAsync(ExpireZSetKey, oldToken);

                tran.Execute();
            }

            // 2. 2개의 키를 renewal 한다.
            {
                // 티켓팅전까지 TTL은 24시간으로 해둔다.
                //  중복로그인하지 않고, 대기열에서 지쳐 나간 경우 24시간 안에는 자동 제거 되게
                var tran = logintokendb.CreateTransaction();
                TimeSpan iniTTL = TimeSpan.FromDays(1);
                _ = tran.StringSetAsync(accountKey, node.loginToken);
                _ = tran.StringSetAsync(newTokenKey, jsonString, expiry: iniTTL);
                // 실행
                await tran.ExecuteAsync();
            }

            return node;
        }

        /// <summary>
        /// 토큰 검증 및 연장.
        ///     반드시 티켓팅 이후에 호출하여 검증할것
        /// </summary>
        /// <param name="loginToken"></param>
        /// <returns></returns>
        public static async Task<AccountSessionNode?> ValidLogInTokenAsync(string loginToken, long contentsticket, long srcaccidx = 0)
        {
            // 컨텐츠 서버들이 접근하기에, IssueWaitingShards 에는 접근하면 안됨

            // 발급을 RedisContext에서 하니 decode도 여기서 한다.
            AccountSessionNode? node = null;
            long accidx = srcaccidx != 0 ? srcaccidx : ExtractAccidx(loginToken);
            var logintokendb = LoginTokenShards.GetLoginTokenRedis(accidx);
            
            string tokenKey = $"{TokenKeyPrefix}{loginToken}";

            var dest = await logintokendb.StringGetAsync(tokenKey);
            if (false == dest.HasValue) return null;

            node = Newtonsoft.Json.JsonConvert.DeserializeObject<AccountSessionNode>(dest.ToString());
            if (null == node || node.limitDT <= DateTime.UtcNow) return null;

            if(!node.isCreatedContentsToken) return null;
            if(node.contentsToken != contentsticket) return null;

            // TT
            TimeSpan updateTTL = TimeSpan.FromSeconds(tokenlimit_sec * 2);
            node.limitDT = DateTime.UtcNow.AddSeconds(tokenlimit_sec);
            
            // ActiveZSetKey 에서 먼저 연장
            await logintokendb.SortedSetAddAsync(
                ActiveZSetKey, accidx,
                DateTimeOffset.UtcNow.AddSeconds(tokenlimit_sec).ToUnixTimeMilliseconds(),
                When.Exists);

            string jsonString = JsonConvert.SerializeObject(node);
            await logintokendb.StringSetAsync(tokenKey, jsonString, expiry: updateTTL);
                        
            return node;
        }
    }
}
