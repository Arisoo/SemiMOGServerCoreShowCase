using Common.StorageModels.AccountProp;
using System.Collections.Generic;

namespace Common.DTO
{
    /// <summary>
    /// 계정에 소속된 자산들을 일괄적으로 한번 쫘악 보내 준다.
    /// </summary>
    public partial class CheckInResponse : ResponseBase
    {
        public List<finances>? finances { get; set; } = null;
    }
}
