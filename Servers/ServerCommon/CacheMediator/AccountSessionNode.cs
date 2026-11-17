using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon.CacheMediator
{
    public partial class AccountSessionNode
    {
        public long accidx { get; set; }
        /// <summary>
        /// 1차 세션키
        /// 클라이언트는 이걸 디코드해서 쓸 필요가 없다. 그냥 던져 주면 된다.
        /// </summary>
        public string loginToken { get; set; }

        public bool isCreatedContentsToken { get; set; } = false;
        /// <summary>
        /// 2차 세션키(대기열을 통과한후 클라이언트는 loginToken과 contentsToken을 헤더에 포함시켜서 보내야함)
        /// 대기열을 통과 티켓팅이 완료되고 실제 서비스 사용시 이 값도 일치해야 함
        /// </summary>
        public long contentsToken { get; set; }

        /// <summary>
        /// TTL, 요청/healthcheck 등을 수행해 이 값을 계속 연장해야, 유지가 됨
        ///     Redis TTL을 사용하더라도~
        /// </summary>

        public DateTime limitDT { get; set; } = DateTime.UtcNow;
    }
}
