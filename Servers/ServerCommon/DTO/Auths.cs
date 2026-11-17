using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon.DTO
{
    /// <summary>
    /// REST에서 login은 POST
    ///     민감함 정보는 Body로!
    ///     GET + Body 는 Reverse Proxy Server(ALB, CloudFront,...)등에서 Body를 버리는 경우가 많음
    ///         Front WAS는 보안/가용성 측면에서 직접 EndPoint를 가지지 않고 ALB, NGINX 를 앞단에 두는 경우가 대부분
    /// </summary>
    public partial class LogInRequest
    {
        /// <summary>
        /// 계정식별자(아이디방식, 타채널에서 얻어온 고유 토큰)
        ///     암호화 해서 관리 하도록
        /// </summary>
        public string credential_token { get; set; }

        /// <summary>
        /// 암호화 해서 관리 하도록
        /// MD5는 암호화 된게 아니다!!
        /// 자체 아이디방식일 경우
        /// 
        /// </summary>
        public string credential_pwd { get; set; }

        /// <summary>
        /// Google
        /// Apple
        /// Naver
        /// 등등등
        /// </summary>
        public string ctype { get; set; } = string.Empty;

    }

    public partial class ResponseBase
    {
        public int errorcode { get; set; }
        public string ec_message { get; set; } = string.Empty;
    }

    public partial class LogInResponse : ResponseBase
    {
        public string session_token { get; set; }
        public long accidx { get; set; }
    }

    public partial class  ContentsTicketResponse : ResponseBase
    {
        /// <summary>
        /// 대기 유무
        /// false 이면 티켓 발급완료, contentsticket을 티켓으로 사용하면 됨
        /// </summary>
        public bool bwaiting { get; set; }
        /// <summary>
        /// bwaiting == true 일때, 대기열 안내 노출 여부
        /// 남은자리가 일정비율 이하일때만 노출되게 하도록한다.
        /// 이땐 남은자리가 있어도 waitnumber를 적절한 수치를 보이게 한다.
        /// </summary>
        public bool bshowwaitnumber { get; set; }
        public long waitnumber { get; set; }

        /// <summary>
        /// 재요청 간격 시간(밀리초)
        /// </summary>
        public long nextreq_delay_ms { get; set; }

        /// <summary>
        /// 대기열 통과후 모든 요청은 logintoken 과 contentsticket을 항상 보내야 함
        /// </summary>
        public long contentsticket {  get; set; } 
    }
}
