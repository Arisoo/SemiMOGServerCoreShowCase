using Common.DTO;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon.Mvc
{
    /// <summary>
    /// 요청측의 간략 정보를 HttpContext.Items 에 저장되어 사용될 구조체
    /// </summary>
    public partial class AccountSessionEssentialInfo
    {
        public string ClientIP = string.Empty;
        public long AccountID;
        public long maindbid;
        public long gamedbid;

        /// <summary>
        /// 에러가 아닐때 후속처리(예: 로깅)를 한다.
        /// </summary>
        public int rtCode;
    }
}
