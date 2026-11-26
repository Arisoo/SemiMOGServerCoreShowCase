using Common.StorageModels.AccountProp;
using System.Collections.Generic;

namespace Common.DTO
{
    /// <summary>
    /// 계정에 소속된 자산들을 일괄적으로 한번 쫘악 보내 준다.
    /// </summary>
    public partial class CheckInResponse : ResponseBase
    {
        public List<finances>? finances { get; set; } = null;
        public List<inventoryitems>? inventoryitems { get; set; } = null;
    }

    public partial class BuyFinanceByJewelRequest
    {
        public int target_type { get; set; }
        public long target_quantities { get; set; }
    }

    public partial class BuyFinanceByJewelResponse : ResponseBase
    {
        /// <summary>
        /// 소모된 jewel 동기화
        /// </summary>
        public finances? sync_finance {  get; set; }

        /// <summary>
        /// 통합 동기화 객체
        /// </summary>
        public AssetUpdatePack updateinfo = new AssetUpdatePack();
    }
}
