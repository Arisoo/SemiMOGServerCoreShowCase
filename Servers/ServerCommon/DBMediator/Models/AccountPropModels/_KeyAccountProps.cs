namespace ServerCommon.DBMediator.Models.AccountPropModels
{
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



}
