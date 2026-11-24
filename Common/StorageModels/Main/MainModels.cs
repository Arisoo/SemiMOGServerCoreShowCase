using System;

// client에는 노출되면 안되는 클래스는 ServerCommon에

namespace Common.StorageModels.Main
{
    // 공통
    //  ridx는 정수 1씩 증가하는 행번호, primary clustered index 로 사용
    //      명확한 이름이 필요할땐 관련된 이름으로 사용할것

    

    public partial class accountmember
    {
        /// <summary>
        /// ridx에 해당되지만, 명확하게 계정번호
        ///     해당 테이블이 소속된 maindb 마다 시작값이 다르다.
        ///     autoincrement 셋팅시 초기값을 소속된 maindb 번호에 맞게 셋팅
        /// </summary>
        public long accidx { get; set; }

        public DateTime create_dt { get; set; }
        public DateTime recent_dt { get; set; }

        public DateTime last_login_dt { get; set; }
    }


}
