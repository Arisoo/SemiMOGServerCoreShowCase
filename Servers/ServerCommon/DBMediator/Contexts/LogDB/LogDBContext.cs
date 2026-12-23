using Dapper;
using ServerCommon.DBMediator.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon.DBMediator.Contexts.LogDB
{
    

    public partial class LogDBContext : DBContext
    {
        public LogDBContext(string connectStr) : base(connectStr)
        {
        }

        public async Task LoginLogAddAsync(useraction_common_log item)
        {
            await _connection.ExecuteAsync(
                """
                
                INSERT useraction_common_logs 
                
                    VALUES(
                        null, 
                        @act_dt, 
                        '@act_guid',                         
                        @act_code, 
                        @act_owner, 
                        '@act_code_name', 
                        '@reasoninfo', 
                        '@result_type', 
                        '@result_idx', 
                        '@result_pre_count', 
                        '@result_post_count', 
                        '@result_chg_count',
                        '@result_name',
                        @level,
                        '@iploc');
                
                """,
                item);
        }

        public async Task CommonLogAddAsync(useraction_common_log item)
        {
            await _connection.ExecuteAsync(
                """
                
                INSERT useraction_common_logs 
                
                    VALUES(
                        null, 
                        @act_dt, 
                        '@act_guid',                         
                        @act_code, 
                        @act_owner, 
                        '@act_code_name', 
                        '@reasoninfo', 
                        '@result_type', 
                        '@result_idx', 
                        '@result_pre_count', 
                        '@result_post_count', 
                        '@result_chg_count',
                        '@result_name',
                        @level,
                        '@iploc');
                
                """,
                item);
        }


        public async Task<List<useraction_common_log>> CommonLog_GetListAsync(long accidx, DateTime start_dt, DateTime end_dt)
        {
            var qr = await _connection.QueryAsync<useraction_common_log>("""select * from useraction_common_logs where act_owner = @accidx and act_dt >= @start_dt and act_dt <= @end_dt""", new
            {
                accidx,
                start_dt,
                end_dt
            });
            
            return qr.ToList();
        }

        public async Task<List<useraction_common_log>> CommonLog_GetListItemLogAsync(long accidx, string idx, DateTime start_dt, DateTime end_dt)
        {
            var qr = await _connection.QueryAsync<useraction_common_log>("""select * from useraction_common_logs where act_owner = @accidx and act_dt >= @start_dt and act_dt <= @end_dt and (result_type = 'item' or result_type='item_paid') and result_idx = @idx """, new
            {
                accidx,
                start_dt,
                end_dt,
                idx
            });
            
            return qr.ToList();
        }

        public async Task<List<useraction_common_log>> CommonLog_GetListByCodeListAsync(long accidx, List<int> codelist, DateTime start_dt, DateTime end_dt)
        {
            string codes = """(""";
            for (int i = 0; i < codelist.Count; i++)
            {
                if (0 < i) codes += """,""";
                codes += codelist[i].ToString();
            }
            codes += """)""";
            //string query = $
            var qr = await _connection.QueryAsync<useraction_common_log>($"""select * from useraction_common_logs where act_owner = @accidx and act_dt >= @start_dt and act_dt <= @end_dt and act_code in {codes}""", new
            {
                accidx,
                start_dt,
                end_dt
            });
            
            return qr.ToList();
        }

        public async Task<List<useraction_common_log>> CommonLog_GetListAsync(long accidx, List<int> codelist, string result_type, string result_idx, DateTime start_dt, DateTime end_dt)
        {
            string codes = """(""";
            for (int i = 0; i < codelist.Count; i++)
            {
                if (0 < i) codes += """,""";
                codes += codelist[i].ToString();
            }
            codes += """)""";
            //string query = $
            var qr = await _connection.QueryAsync<useraction_common_log>($"""select * from useraction_common_logs where act_owner = @accidx and act_dt >= @start_dt and act_dt <= @end_dt  and act_code in {codes} and result_type = @result_type and result_idx=@result_idx""", new
            {
                accidx,
                result_idx,
                result_type,
                start_dt,
                end_dt
            });
            
            return qr.ToList();
        }

        public async Task<List<useraction_common_log>> CommonLog_GetListByReasonLikeAsync(long accidx, List<int> codelist, string reasoninfo, DateTime start_dt, DateTime end_dt)
        {
            string codes = """(""";
            for (int i = 0; i < codelist.Count; i++)
            {
                if (0 < i) codes += """,""";
                codes += codelist[i].ToString();
            }
            codes += """)""";
            //string query = $
            var qr = await _connection.QueryAsync<useraction_common_log>($"""select * from useraction_common_logs where act_owner = @accidx and act_dt >= @start_dt and act_dt <= @end_dt  and act_code in {codes} and reasoninfo like @reasoninfo""", new
            {
                accidx,
                reasoninfo,
                start_dt,
                end_dt

            });
            
            return qr.ToList();
        }

        public async Task<List<useraction_common_log>> CommonLog_GetListAsync(long accidx, DateTime start_dt, DateTime end_dt, int act_code)
        {
            var qr = await _connection.QueryAsync<useraction_common_log>("""select * from useraction_common_logs where act_owner = @accidx and act_dt >= @start_dt and act_dt <= @end_dt and act_code = @act_code""", new
            {
                accidx,
                start_dt,
                end_dt,
                act_code
            });
            
            return qr.ToList();
        }
    }
}
