using System;
using System.Collections.Generic;
using System.Text;

namespace Common.StorageModels.AccountProp
{
    public enum AssetType
    {
        None,
        // ft => paid, free 형태로 finances 테이블에 저장
        FT_Gold, 
        /// <summary>
        /// finance 동기화시엔 이걸 사용,
        ///     finance에 free,paid 필드로 구분되어 있기 때문
        /// </summary>
        FT_Jewel,
        FT_Jewel_Free,
        FT_Jewel_Paid,


        // ticket은 cur, freemax, freechargedt 형태로 tickets 테이블에 저장

        Ticket_Stamina = 200001,

        Item_Card = 500001,

        // 여기는 보상 테이블에서 사용하는 값들
        //  실제 보유자산유형 값으론 쓰지 못함
        //  예: 등급_카드, 1등급,
        RewardSpecial_1 = 9000001,
    }
}
