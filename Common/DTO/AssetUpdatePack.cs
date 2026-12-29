using Common.StorageModels.AccountProp;
using System;
using System.Collections.Generic;
using System.Text;

namespace Common.DTO
{
    

    /// <summary>
    /// 플러스 관점에서 갱신할 에셋[자산] 목록 통합 구조체
    ///     꼭 증가 맥락으로만 오는것이 아니라, 교체하는 형태를 취해야함, 
    ///     응답으로 받은 대상 에셋이 클라이언트측에 없는 경우엔 추가를 해야함
    ///     주의: full replace sync 가 아님!!
    ///         즉 클라측엔 있는데, 여기엔 없다? 그것은 변경사항이 없다는 뜻이다.
    /// </summary>
    public partial class AssetUpdatePack
    {
        /// <summary>
        /// type별로 받은 정보들
        /// </summary>
        public List<AssetCommonDesc> rcvinfos { get; set; } = new List<AssetCommonDesc>();

        #region sync // 찾아서 교체해 주면 된다. 없으면 추가

        public Dictionary<int, finances> finances { get; set; }

        public Dictionary<long, inventoryitems> inventoryitems { get; set; }

        #endregion
    }
}
