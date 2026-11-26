using Common.StorageModels.AccountProp;
using Dapper;
using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace ServerCommon.DBMediator.Contexts.GameDB
{
    public partial class GameDBContext : DBContext
    {
        public async Task<List<inventoryitems>?> inventoryitems_GetListAsync(long accidx, MySqlTransaction? tran = null)
        {
            try
            {
                // 필드명을 다 나열하는것은 Dapper 맵핑 모호성 오류를 원천차단하기 위함
                var qr = await _connection.QueryAsync<inventoryitems>("""select ridx,accidx,slotidx,itemguid,itemidx,count from inventoryitems where accidx = @accidx""", new { accidx }, tran);
                return qr.ToList();
            }
            catch (Exception)
            {
                return null;
            }
        }

        public async Task<inventoryitems?> inventoryitems_GetAsync(long accidx, long slotidx, MySqlTransaction? tran = null)
        {
            try
            {
                // 필드명을 다 나열하는것은 Dapper 맵핑 모호성 오류를 원천차단하기 위함
                var qr = await _connection.QueryAsync<inventoryitems>("""select ridx,accidx,slotidx,itemguid,itemidx,count from inventoryitems where accidx = @accidx and slotidx = @slotidx""", new { accidx, slotidx }, tran);
                return qr.FirstOrDefault();
            }
            catch (Exception)
            {
                return null;
            }
        }

        public async Task inventoryitems_AddAsync(inventoryitems data, MySqlTransaction? tran = null)
        {
            // await 호출측에 예외를 그대로 전파하기
            await _connection.ExecuteAsync("""insert inventoryitems(accidx,slotidx,itemguid,itemidx,count) values(@accidx,@slotidx,@itemguid,@itemidx,@count);"""
                , data, tran);
        }

        public async Task inventoryitems_UpdateBySlotIdxAsync(inventoryitems data, MySqlTransaction? tran = null)
        {
            // await 호출측에 예외를 그대로 전파하기
            await _connection.ExecuteAsync(
@"""
update inventoryitems set 
itemguid=@itemguid,
itemidx=@itemidx,
count=@count
where accidx=@accidx and slotidx=@slotidx
""",
              data, tran);
        }
    }
}
