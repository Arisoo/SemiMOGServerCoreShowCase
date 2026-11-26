using System;

namespace Common.StorageModels.AccountProp
{
    // Common은 클라이언트가 공통으로 쓰이는 저장계층 클래스를 정의
    //  따라서 여기선 추후에 ridx 처럼 클라이언트에게 불필요한 필드를 제거, ServerCommon에서 상속받아 추가하는식
    //  상위 클래스에 맞게 DTO로 보낼려면 상위계층 인스턴스화 만들어서 보내야, 불필요한 필드 필드를 막을 수 있다.

    /// <summary>
    /// 계정의 실제 자산 테이블들을 접근하는 트랜잭션을 실행시 
    ///     항상 select * from account_prime_props where accidx = @accidx for update 로 진입제어
    ///     한 계정에 대한 모든 트랜잭션/요청의 동시성 처리는 꼭 1개씩 순차 처리하는게 원칙
    ///     
    /// </summary>
    public partial class account_prime_props
    {
        public long ridx {  get; set; }
        public long accidx { get; set; }
        public DateTime recent_dt { get; set; }
    }

    public partial class finances
    {
        public long ridx { get; set; }
        public long accidx { get; set; }
        public int fidx { get; set; }
        public long free_quantities { get; set; }
        public long paid_quantities { get; set; }

    }

    public partial class inventoryitems
    {
        public long ridx { get; set; }
        public long accidx { get; set; }
        /// <summary>
        /// 인벤토리슬롯의 키값은 보통 이것에 해당됨
        /// </summary>
        public long slotidx { get; set; }
        /// <summary>
        /// 이 값으로 index 만들지 말것, 지나치게 dbms-ram 만 많이 차지함
        ///     하지만 item의 고유 시리얼값은 유지해야함
        ///     거래가 일어나지 않는 전형적인 JRPG 폰게임이라면 필요하지 않음
        ///         이런 유형은 slotidx조차도 필요없고 itemidx 단위로 관리되는 경우가 많음
        /// </summary>
        public string itemguid { get; set; }
        public long itemidx { get; set; }
        public long count { get; set; }

    }




}
