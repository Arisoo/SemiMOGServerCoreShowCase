using System;
using System.Collections.Generic;
using System.Text;

namespace Common.StorageModels.AccountProp
{
    public enum AssetType
    {
        None,
        FT_Gold, 
        /// <summary>
        /// 특별한 경우가 아니라면 Free, Paid 구분된 타입을 사용
        /// </summary>
        FT_Jewel,
        FT_Jewel_Free,
        FT_Jewel_Paid,
        FT_Stamina,

        Item_Card = 100001,

        // 여기는 보상 테이블에서 사용하는 값들
        //  실제 보유자산유형 값으론 쓰지 못함
        //  예: 등급_카드, 1등급,
        RewardSpecial_1 = 9000001,
    }
}
