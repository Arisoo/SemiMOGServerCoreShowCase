using Common.StorageModels.AccountProp;
using Common.StorageModels.Main;
using Dapper;
using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon.DBMediator.Contexts.GameDB
{
    /// <summary>
    /// AccountProps 테이블들, 보통 여기를 GameDB 라고 일컫음
    /// </summary>
    public partial class GameDBContext : DBContext
    {
        public GameDBContext(string connectStr) : base(connectStr)
        {
        }

        /// <summary>
        /// GameDB에서 main 자산에 해당되는 GameMemberTable
        ///     이 행을 가장 먼저 잠금 취득함으로써, 해당 계정의 모든 트랜잭션을 순차 제어함
        /// </summary>
        /// <param name="accidx"></param>
        /// <param name="tran"></param>
        /// <returns></returns>
        public async Task<account_prime_props?> account_prime_props_GetLockAsync(long accidx, MySqlTransaction? tran = null)
        {            
            try
            {
                var qr = await _connection.QueryAsync<account_prime_props>("""select ridx,accidx,recent_dt from account_prime_props where accidx = @accidx for update""", new { accidx }, tran);
                return qr.FirstOrDefault();
            }
            catch (Exception)
            {
                throw;
            }
        }

        /// <summary>
        /// account_prime_props 추가
        /// </summary>
        /// <param name="accidx"></param>
        /// <returns>영향받은 행, 1 미만이면 실패</returns>
        public async Task<int> account_prime_props_AddAsync(long accidx, MySqlTransaction? tran = null)
        {
            try
            {
                await _connection.ExecuteAsync("""insert account_prime_props(accidx,recent_dt) values(@accidx,NOW());""", new { accidx }, tran);
                return 1;
            }
            catch (Exception)
            {
                throw;
            }
        }

        public async Task<int> finances_AddAsync(finances item, MySqlTransaction? tran = null)
        {
            try
            {
                await _connection.ExecuteAsync("""insert finances(accidx,fidx,free_quantities,paid_quantities) values(@accidx,@fidx,@free_quantities,@paid_quantities);""", 
                    item, tran);
                return 1;
            }
            catch (Exception)
            {
                return 0;
            }
        }



        public async Task< List<finances>? > finances_GetListAsync(long accidx, MySqlTransaction? tran = null)
        {
            try
            {
                // 필드명을 다 나열하는것은 Dapper 맵핑 모호성 오류를 원천차단하기 위함
                var qr = await _connection.QueryAsync<finances>("""select ridx,accidx,fidx,free_quantities,paid_quantities from finances where accidx = @accidx""", new { accidx }, tran);
                return qr.ToList();
            }
            catch (Exception)
            {
                return null;
            }
        }

        public async Task<finances?> finances_GetAsync(long accidx, int fidx, MySqlTransaction? tran = null)
        {
            try
            {
                // 필드명을 다 나열하는것은 Dapper 맵핑 모호성 오류를 원천차단하기 위함
                var qr = await _connection.QueryAsync<finances>("""select ridx,accidx,fidx,free_quantities,paid_quantities from finances where accidx = @accidx and fidx=@fidx""", new { accidx, fidx }, tran);
                return qr.FirstOrDefault();
            }
            catch (Exception)
            {
                return null;
            }
        }

        public async Task<int> finances_UpdateAsync(finances data, MySqlTransaction? tran = null)
        {
            // await 호출측에 예외를 그대로 전파하기
            var rt = await _connection.ExecuteAsync(
@"""
update finances set 
free_quantities=@free_quantities,
paid_quantities=@paid_quantities
where accidx=@accidx and fidx=@fidx
""",
              data, tran);

            return rt;
        }

        public async Task<int> finances_UpdateFreeAsync(long accidx, int fidx, long count, MySqlTransaction? tran = null)
        {
            // await 호출측에 예외를 그대로 전파하기
            var rt = await _connection.ExecuteAsync(
@"""
update finances set 
free_quantities=free_quantities+@count
where accidx=@accidx and fidx=@fidx
""",
              new { accidx, fidx, count }, tran);

            return rt;
        }

        public async Task<int> finances_UpdatePaidAsync(long accidx, int fidx, long count, MySqlTransaction? tran = null)
        {
            // await 호출측에 예외를 그대로 전파하기
            var rt = await _connection.ExecuteAsync(
@"""
update finances set 
paid_quantities=paid_quantities+@count
where accidx=@accidx and fidx=@fidx
""",
              new { accidx, fidx, count }, tran);

            return rt;
        }
    }
}
