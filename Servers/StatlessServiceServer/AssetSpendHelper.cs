using Common.DTO;
using Common.StorageModels.AccountProp;
using MySql.Data.MySqlClient;
using ServerCommon.DBMediator.Contexts.GameDB;
using ServerCommon.DBMediator.Models;

namespace StatlessServiceServer
{
    public static partial class AssetSpendHelper
    {
        //public static async Task<ErrorCode> SpendFinanceAsync(AssetType pt, long needcount,
        //    GameDBContext gdb, MySqlTransaction tran, 
        //    useraction_common_log uac_leader, List<useraction_common_log> uacloglist,
        //    List<finances> sync_fin)
        public static async Task<ErrorCode> SpendFinanceAsync(AssetType pt, long needcount,
            GameDBContext gdb, MySqlTransaction tran,List<finances> sync_fin)
        {
            switch (pt)
            {
                default: return ErrorCode.ExpiredSession;

                case AssetType.FT_Gold:
                    {
                        var srcfin = sync_fin.FirstOrDefault(row => row.fidx == (int)AssetType.FT_Gold);
                        if(null == srcfin) return ErrorCode.NotEnoughGold;
                        
                        // gold는 free만 존재
                        if (srcfin.free_quantities < needcount) return ErrorCode.NotEnoughGold;

                        srcfin.free_quantities -= needcount;

                        await gdb.finances_UpdateAsync(srcfin, tran);

                        //// logging
                        //useraction_common_log log = new useraction_common_log(uac_leader);
                        //log.result_type = ((AssetType)srcfin.fidx).ToString();
                        //log.result_pre_count = srcfin.free_quantities + needcount;
                        //log.result_chg_count = -needcount;
                        //log.result_post_count = srcfin.free_quantities;
                        //uacloglist.Add(log);
                        
                    }
                    break;

                case AssetType.FT_Jewel:
                    {
                        var srcfin = sync_fin.FirstOrDefault(row => row.fidx == (int)AssetType.FT_Jewel);
                        if (null == srcfin) return ErrorCode.NotEnoughJewel;
                        if (srcfin.free_quantities + srcfin.paid_quantities < needcount) return ErrorCode.NotEnoughJewel;

                        if (needcount <= srcfin.free_quantities)
                        {
                            srcfin.free_quantities -= needcount;

                            await gdb.finances_UpdateAsync(srcfin, tran);

                            //useraction_common_log log = new useraction_common_log(uac_leader);
                            //log.result_type = AssetType.FT_Jewel_Free.ToString();
                            //log.result_pre_count = srcfin.free_quantities + needcount;
                            //log.result_chg_count = -needcount;
                            //log.result_post_count = srcfin.free_quantities;
                            //uacloglist.Add(log);
                        }
                        else
                        {                            

                            long oldcnt = srcfin.free_quantities;
                            long paycnt = needcount - srcfin.free_quantities;
                            srcfin.free_quantities = 0;
                            srcfin.paid_quantities -= paycnt;

                            await gdb.finances_UpdateAsync(srcfin, tran);

                            //// logging
                            //{
                            //    useraction_common_log log = new useraction_common_log(uac_leader);
                            //    log.result_type = AssetType.FT_Jewel_Free.ToString();
                            //    log.result_pre_count = oldcnt;
                            //    log.result_chg_count = -oldcnt;
                            //    log.result_post_count = 0;
                            //    uacloglist.Add(log);
                            //}

                            //{
                            //    useraction_common_log log = new useraction_common_log(uac_leader);
                            //    log.result_type = AssetType.FT_Jewel_Paid.ToString();
                            //    log.result_pre_count = srcfin.paid_quantities + paycnt;
                            //    log.result_chg_count = -paycnt;
                            //    log.result_post_count = srcfin.paid_quantities;
                            //    uacloglist.Add(log);
                            //}
                        }
                    }
                    break;
            }

            return ErrorCode.Success;

        }
    }
}
