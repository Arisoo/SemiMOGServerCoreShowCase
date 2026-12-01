using Common.DTO;
using Common.StorageModels.AccountProp;
using MySql.Data.MySqlClient;
using ServerCommon.DBMediator.Contexts.GameDB;
using ServerCommon.DBMediator.Models;

namespace StatlessServiceServer
{
    /// <summary>
    /// 필요한 경우 db loading을 한다.
    /// </summary>
    public partial class AssetSpendHelper
    {
        public long accidx;
        public GameDBContext gdb;
        public MySqlTransaction tran;
        public List<finances> finlist = new List<finances>(5);
        public useraction_common_log uac_leader;
        public List<useraction_common_log>? uacloglist;

        //public static async Task<ErrorCode> SpendFinanceAsync(AssetType pt, long needcount,
        //    GameDBContext gdb, MySqlTransaction tran, 
        //    useraction_common_log uac_leader, List<useraction_common_log> uacloglist,
        //    List<finances> sync_fin)
        public  async Task<ErrorCode> SpendFinanceAsync(AssetType pt, long needcount)
        {
            switch (pt)
            {
                default: return ErrorCode.ExpiredSession;

                case AssetType.FT_Gold:
                    {
                        var srcfin = finlist.FirstOrDefault(row => row.fidx == (int)AssetType.FT_Gold);
                        if (null == srcfin)
                        {
                            srcfin = await gdb.finances_GetAsync(accidx, (int)pt, tran);
                            if(null == srcfin) return ErrorCode.NotEnoughGold;
                            finlist.Add(srcfin);
                        }
                        
                        // gold는 free만 존재
                        if (srcfin.free_quantities < needcount) return ErrorCode.NotEnoughGold;

                        srcfin.free_quantities -= needcount;

                        await gdb.finances_UpdateAsync(srcfin, tran);

                        // logging
                        useraction_common_log log = new useraction_common_log(uac_leader);
                        log.result_type = ((AssetType)srcfin.fidx).ToString();
                        log.result_pre_count = (srcfin.free_quantities + needcount).ToString();
                        log.result_chg_count = (-needcount).ToString();
                        log.result_post_count = (srcfin.free_quantities).ToString();
                        uacloglist?.Add(log);

                    }
                    break;

                case AssetType.FT_Jewel:
                    {
                        var srcfin = finlist.FirstOrDefault(row => row.fidx == (int)AssetType.FT_Gold);
                        if (null == srcfin)
                        {
                            srcfin = await gdb.finances_GetAsync(accidx, (int)pt, tran);
                            if (null == srcfin) return ErrorCode.NotEnoughJewel;
                            finlist.Add(srcfin);
                        }
                        if (srcfin.free_quantities + srcfin.paid_quantities < needcount) return ErrorCode.NotEnoughJewel;

                        if (needcount <= srcfin.free_quantities)
                        {
                            srcfin.free_quantities -= needcount;

                            await gdb.finances_UpdateAsync(srcfin, tran);

                            useraction_common_log log = new useraction_common_log(uac_leader);
                            log.result_type = AssetType.FT_Jewel_Free.ToString();
                            log.result_pre_count = (srcfin.free_quantities + needcount).ToString();
                            log.result_chg_count = (-needcount).ToString();
                            log.result_post_count = (srcfin.free_quantities).ToString();
                            uacloglist?.Add(log);
                        }
                        else
                        {                            

                            long oldcnt = srcfin.free_quantities;
                            long paycnt = needcount - srcfin.free_quantities;
                            srcfin.free_quantities = 0;
                            srcfin.paid_quantities -= paycnt;

                            await gdb.finances_UpdateAsync(srcfin, tran);

                            // logging
                            {
                                useraction_common_log log = new useraction_common_log(uac_leader);
                                log.result_type = AssetType.FT_Jewel_Free.ToString();
                                log.result_pre_count = (oldcnt).ToString();
                                log.result_chg_count = (-oldcnt).ToString();
                                log.result_post_count = "0";
                                uacloglist?.Add(log);
                            }

                            {
                                useraction_common_log log = new useraction_common_log(uac_leader);
                                log.result_type = AssetType.FT_Jewel_Paid.ToString();
                                log.result_pre_count = $"{srcfin.paid_quantities + paycnt}";
                                log.result_chg_count = $"{-paycnt}";
                                log.result_post_count = $"{srcfin.paid_quantities}";
                                uacloglist?.Add(log);
                            }
                        }
                    }
                    break;
            }

            return ErrorCode.Success;

        }
    }
}
