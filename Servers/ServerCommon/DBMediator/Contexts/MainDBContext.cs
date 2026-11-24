using Common.StorageModels.Main;
using Dapper;
using MySql.Data.MySqlClient;
using ServerCommon.DBMediator.Models;

namespace ServerCommon.DBMediator.Contexts
{
    public partial class MainDBContext : DBContext
    {
        public MainDBContext(string connectStr) : base(connectStr)
        {
        }

        public async Task<loginresult?> Account_LogIn(string _cd_type, string _acctoken, string _nation, string _pwdtoken, long _tokensum, MySqlTransaction tran = null)
        {
            try
            {
                var sql = "sp_accountlogin";
                var values = new { _cd_type, _nation, _acctoken, _pwdtoken, _tokensum };

                var qr = await _connection.QueryAsync<loginresult>(sql, values,
                    commandType: System.Data.CommandType.StoredProcedure,
                    transaction: tran);

                return qr.FirstOrDefault();
            }
            catch (Exception ex) 
            {
                return null;
            }
        }

        
        /// <summary>
        /// 계정의 GameDBShard 링크정보 얻어오기
        /// </summary>
        /// <param name="accidx"></param>
        /// <param name="tran"></param>
        /// <returns></returns>
        public async Task<account_props_shardlink?> Account_GetShardDBLinkAsync(long accidx, MySqlTransaction tran = null)
        {
            //return _connection.Query<accountshardlink>("select accidx,shard_uid from accountshardlink where accidx = @accidx", new { accidx }, tran).FirstOrDefault();
            try
            {
                var qr = await _connection.QueryAsync<account_props_shardlink>("select accidx,shardid from account_props_shardlink where accidx = @accidx", new { accidx }, tran);
                return qr.FirstOrDefault();
            }
            catch (Exception ex)
            {
                return null;
            }
        }

        public async Task<int> Account_AddPropsShardDBLinkAsync(long accidx, long shardid, MySqlTransaction tran = null)
        {
            //return _connection.Execute("insert accountshardlink(accidx,shardid) values(@accidx, @shardid);", new { accidx, shardid }, tran);

            try
            {
                await _connection.ExecuteAsync("insert account_props_shardlink(accidx,shardid) values(@accidx, @shardid);", new { accidx, shardid }, tran);
                return 1;
            }
            catch (Exception ex)
            {
                return 0;
            }
        }


        public async Task<accountmember?> accountmember_GetAsync(long idx, MySqlTransaction tran = null)
        {
            //return _connection.Query<accountmember>("select * from accountmember where accidx = @idx", new { idx }, tran).FirstOrDefault();
            try
            {
                var qr = await _connection.QueryAsync<accountmember>("select * from accountmember where accidx = @idx", new { idx }, tran);
                return qr.FirstOrDefault();
            }
            catch (Exception ex)
            {
                return null;
            }
        }

        /// <summary>
        /// select ... for update 하여 잠근다.
        /// </summary>
        /// <param name="accidx"></param>
        /// <param name="tran"></param>
        /// <returns></returns>
        public async Task<accountmember?> accountmember_GetLockAsync(long accidx, MySqlTransaction tran = null)
        {
            //return _connection.Query<accountshardlink>("select accidx,shard_uid from accountshardlink where accidx = @accidx", new { accidx }, tran).FirstOrDefault();
            try
            {
                var qr = await _connection.QueryAsync<accountmember>("select accidx,create_dt,recent_dt,last_login_dt from accountmember where accidx = @accidx for update", new { accidx }, tran);
                return qr.FirstOrDefault();
            }
            catch (Exception ex)
            {
                return null;
            }
        }
    }
}
