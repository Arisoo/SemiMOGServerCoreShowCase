using ServerCommon.DBMediator.Models;
using Dapper;
using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon.DBMediator.Contexts
{
    /// <summary>
    /// 서버 환경등, 서버가 접속해서 얻어가는 정보를 유지 관리
    /// </summary>
    public partial class ConfigDBContext : DBContext
    {
        public ConfigDBContext(string connectStr) : base(connectStr)
        {
        }


        public async Task<IReadOnlyList<IMainDBInfoReadOnly>?> MainDB_GetList()
        {
            try
            {
                var qr = await _connection.QueryAsync<main_dblist>("select * from main_dblist order by shardid");
                //return qr.FirstOrDefault();
                return qr.Cast<IMainDBInfoReadOnly>().ToList().AsReadOnly();
            }
            catch (Exception ex)
            {
                return null;
            }
        }

        public async Task<IReadOnlyList<IAccountPropDBInfoReadOnly>?> AccountPropDB_GetList()
        {
            try
            {
                var qr = await _connection.QueryAsync<account_props_dblist>("select * from account_props_dblist order by shardid");
                //return qr.FirstOrDefault();
                return qr.Cast<IAccountPropDBInfoReadOnly>().ToList().AsReadOnly();
            }
            catch (Exception ex)
            {
                return null;
            }
        }

        public async Task<IReadOnlyList<IRedisDBInfoReadOnly>?> LoginTokenRedisDB_GetList()
        {
            try
            {
                var qr = await _connection.QueryAsync<logintokenredis_dblist>("select * from logintokenredis_dblist order by shardid");
                //return qr.FirstOrDefault();
                return qr.Cast<IRedisDBInfoReadOnly>().ToList().AsReadOnly();
            }
            catch (Exception ex)
            {
                return null;
            }
        }

        public async Task<IReadOnlyList<IRedisDBInfoReadOnly>?> IssueWaitingRedisDB_GetList()
        {
            try
            {
                var qr = await _connection.QueryAsync<issuewaitingredis_dblist>("select * from issuewaitingredis_dblist order by shardid");
                //return qr.FirstOrDefault();
                return qr.Cast<IRedisDBInfoReadOnly>().ToList().AsReadOnly();
            }
            catch (Exception ex)
            {
                return null;
            }
        }
    }
}
