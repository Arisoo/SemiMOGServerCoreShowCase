using System;
using System.Collections.Generic;
using System.Text;

namespace Common.DTO
{
    public partial class ResponseBase
    {
        public int errorcode { get; set; }
        public string ec_message { get; set; } = string.Empty;
    }

    /// <summary>
    /// 프로토콜을 오갈때 특히 보상무엇을 받았다를 표현할때 type,idx,cnt 형태로 일반화해서 표현한 구조체
    ///     통신량을 줄이기 위해 필드이름은 최대한 축약했음
    /// </summary>
    public partial class AssetCommonDesc
    {
        /// <summary>
        /// AssetType 참고
        /// </summary>
        public int type { get; set; }

        /// <summary>
        /// 골드,주얼의 경우엔 idx가 없고 cnt만 존재
        /// </summary>
        public long idx { get; set; }

        /// <summary>
        /// 수량
        /// </summary>
        public long cnt { get; set; }

    }
}
