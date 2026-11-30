using ServerCommon.DBMediator.Contexts;
using ServerCommon.DBMediator.Models;
using System.Text;

namespace ServerCommon
{
    public static partial class ConfigHolder
    {
        /// <summary>
        /// maindb info list
        /// </summary>
        public static IReadOnlyList<IMainDBInfoReadOnly>? main_Dblists = null;

        /// <summary>
        /// gamedb info list
        /// </summary>
        public static IReadOnlyList<IAccountPropDBInfoReadOnly>? account_Props_Dblists = null;

        /// <summary>
        /// token redis list
        /// </summary>
        public static IReadOnlyList<IRedisDBInfoReadOnly>? logintokenredis_Dblists = null;

        /// <summary>
        ///   대기열 기능에서 사용할 Redis 서버들
        /// </summary>
        public static IReadOnlyList<IRedisDBInfoReadOnly>? issuewaitingredis_Dblists = null;
        //protected static List<>

        public static async Task Load(string connectionstr)
        {
            using (ConfigDBContext db = new ConfigDBContext(connectionstr))
            {                
                

                var redisdblist = await db.LoginTokenRedisDB_GetList();
                logintokenredis_Dblists = redisdblist;

                var iwredisdblist = await db.IssueWaitingRedisDB_GetList();
                issuewaitingredis_Dblists = iwredisdblist;

                var maindblist = await db.MainDB_GetList();
                main_Dblists = maindblist;

                var apdblist = await db.AccountPropDB_GetList();
                account_Props_Dblists = apdblist;
            }

            if (null == main_Dblists || 1 > main_Dblists.Count) throw new Exception("main_dblist table nothing, must setting");
            if (null == account_Props_Dblists || 1 > account_Props_Dblists.Count) throw new Exception("account_props_dblist table nothing, must setting");

        }

        public static IRedisDBInfoReadOnly GetLoginTokenRedisDBInfo(long accidx)
        {
            long idx = accidx % logintokenredis_Dblists.Count;
            return logintokenredis_Dblists[(int)idx];
        }
        public static IRedisDBInfoReadOnly? GetLoginTokenRedisDBInfoByShardIdx(long shardidx)
        {
            return logintokenredis_Dblists.FirstOrDefault(row => row.shardid == shardidx);
        }

        public static IRedisDBInfoReadOnly GetIssueWaitingRedisDBInfo(long accidx)
        {
            long idx = accidx % issuewaitingredis_Dblists.Count;
            return issuewaitingredis_Dblists[(int)idx];
        }
        public static IRedisDBInfoReadOnly? GetIssueWaitingRedisDBInfoByShardIdx(long shardidx)
        {
            return issuewaitingredis_Dblists.FirstOrDefault(row => row.shardid == shardidx);
        }

        /// <summary>
        /// 인증시 클라이언트가 건넨 계정명이나 계정토큰(태처널에서 인증한)으로 실제 계정기본정보가 위치할 MainDB 결정
        /// </summary>
        /// <param name="token">앞뒤 white space를 반드시 trim 해서 줄것</param>
        /// <returns></returns>
        public static Tuple<long , long> DecisionMainDBShard(string token)
        {
            long byteSum = Encoding.UTF8.GetBytes(token).Sum(x => (long)x);
            long idx = byteSum % main_Dblists.Count;
            return new Tuple<long,long>(main_Dblists[(int)idx].shardid, byteSum);
        }

        public static IMainDBInfoReadOnly? GetMainDBShardInfo(long id)
        {
            return main_Dblists.FirstOrDefault(row => row.shardid == id);
        }

        /// <summary>
        /// 계정번호로 소속된 MainDBShard 정보 얻어내기
        /// </summary>
        /// <param name="accidx"></param>
        /// <returns></returns>
        public static IMainDBInfoReadOnly? GetMainDBShardInfoByAccId(long accidx)
        {
            //return main_Dblists.FirstOrDefault(row => row.shardid == id);
            return main_Dblists.FirstOrDefault(row => row.accidx_start <= accidx && row.accidx_end >= accidx);
        }


        public static long DecisionAccountPropDBShard(long accidx)
        {
            long idx = accidx % account_Props_Dblists.Count;
            return account_Props_Dblists[(int)idx].shardid;
        }

        public static IAccountPropDBInfoReadOnly? GetAccountPropDBInfo(long id)
        {
            return account_Props_Dblists.FirstOrDefault(row => row.shardid == id);
        }
                
    }
}
