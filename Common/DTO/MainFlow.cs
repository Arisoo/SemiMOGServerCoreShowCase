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
        // 얼마를 소비했다라는 안내성 정보 필드는 따라 둬야 하고 요청마다 다르다.
        #region spend notice parts
        #endregion

        // 동기화 규칙
        //  소모파트를 먼저 찾아 갱신한다,
        //  그리고 updateinfo 를 반영한다.
        //  소모측에도 gold, updateinfo 에도 gold가 있더라도 순서되로 일괄 갱신할것

        #region request-matched minus or decreamentable sync parts
        /// <summary>
        /// 소모된 jewel 동기화
        /// </summary>
        public finances? sync_finance {  get; set; }
        #endregion

        #region response-result increasable and rewardable sync parts
        /// <summary>
        /// 통합 동기화 객체
        ///     무엇을 취득했다는 updateinfo.rcvinfos에 통합되어 있다.
        /// </summary>
        public AssetUpdatePack updateinfo = new AssetUpdatePack();
        #endregion
    }
}
