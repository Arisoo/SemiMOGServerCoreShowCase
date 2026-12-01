using Common.DTO;
using Common.StorageModels.AccountProp;
using MySql.Data.MySqlClient;
using ServerCommon.DBMediator.Contexts.GameDB;
using ServerCommon.DBMediator.Models;

namespace StatlessServiceServer
{
    /// <summary>
    /// 자산 증가 및 updatePack 반영 헬퍼 클래스
    ///     함수 호출 맥락에서 select도 같이 수행한다.
    ///     보통 spend 맥락에서 동기화된 자산 객체들을 넘겨 주면 된다.
    /// 호출시마다 db query가 일어나는 버전
    ///     아래 형태는 지원하지 않음
    ///         dbquery 개선 - 요청에서 에셋 증가가 여러번 일어날 경우, 로깅은 개별적으로 하고, db query는 한번에 flush해야하는데
    ///          즉 이 클래스로 처리시엔 에셋 증가 단위로 db query가 일어남
    /// </summary>
    public partial class AssetTakingHelper
    {
        public GameDBContext db;
        public MySqlTransaction tran;
        public long accidx;

        /// <summary>
        /// response 등의 객체걸 레퍼런싱해준다.
        /// </summary>
        public AssetUpdatePack updatePack;        
        
        /// <summary>
        /// 응답등에서 가져다 쓸땐 tolist등하거나 할것
        /// </summary>
        public Dictionary<int, finances> finDict = new Dictionary<int, finances>();

        public useraction_common_log uac_leader;
        public List<useraction_common_log>? uacloglist;

        public async Task<finances> GoldIncAsync(long gold_add)
        {
            int goldFidx = (int)AssetType.FT_Gold;
            

            bool bInserted = false;
            // 이미 캐싱되어 있나?
            if (!finDict.TryGetValue(goldFidx, out var gold))
            {
                // 캐싱안되어 있으면 db에서 읽어와
                gold = await db.finances_GetAsync(accidx, (int)AssetType.FT_Gold, tran);
                if (null == gold)
                {
                    // 최초 생성이야
                    bInserted = true;                    
                    gold = new finances { accidx = accidx, fidx = (int)AssetType.FT_Gold, free_quantities = gold_add, paid_quantities = 0 };
                    await db.finances_AddAsync(gold, tran);                    
                }

                finDict[goldFidx] = gold;
            }

            useraction_common_log log_gold = new useraction_common_log(uac_leader);
            uacloglist?.Add(log_gold);
            log_gold.result_type = AssetType.FT_Gold.ToString();
            log_gold.result_chg_count = $"{gold_add}";

            if (!bInserted)
            {
                // update로 진행해야함 
                gold.free_quantities += gold_add;
                await db.finances_UpdateAsync(gold, tran);
            }
            // 로깅 수량부분
            log_gold.result_pre_count = $"{gold.free_quantities-gold_add}";            
            log_gold.result_post_count = $"{gold.free_quantities}";

            updatePack.finances = finDict;

            return gold;
        }
    }
}
