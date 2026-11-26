using Common.StorageModels.AccountProp;
using System;
using System.Collections.Generic;
using System.Text;

namespace Common.DTO
{
    /// <summary>
    /// 프로토콜을 오갈때 특히 보상무엇을 받았다를 표현할때 type,idx,cnt 형태로 일반화해서 표현한 구조체
    ///     통신량을 줄이기 위해 필드이름은 최대한 축약했음
    /// </summary>
    public partial class AssetCommonDesc
    {
        /// <summary>
        /// AssetType 참고
        /// </summary>
        public int type;

        /// <summary>
        /// 골드,주얼의 경우엔 idx가 없고 cnt만 존재
        /// </summary>
        public long idx;

        /// <summary>
        /// 수량
        /// </summary>
        public long cnt;

    }

    /// <summary>
    /// 플러스 관점에서 갱신할 에셋[자산] 목록 통합 구조체
    /// </summary>
    public partial class AssetUpdatePack
    {
        /// <summary>
        /// type별로 받은 정보들
        /// </summary>
        public List<AssetCommonDesc> rcvinfos { get; set; } = new List<AssetCommonDesc>();

        #region sync // 찾아서 교체해 주면 된다. 없으면 추가

        public List<finances> finances { get; set; } = new List<finances>();

        public List<inventoryitems> inventoryitems { get; set; } = new List<inventoryitems>();

        #endregion
    }
}
