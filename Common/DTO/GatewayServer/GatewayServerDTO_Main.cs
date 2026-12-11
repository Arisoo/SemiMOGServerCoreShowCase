using System;
using System.Collections.Generic;
using System.Text;

namespace Common.DTO.GatewayServer
{
    public partial class CheckInMatchingWorldRequest
    {
        public string loginToken {  get; set; }
        public long contentsTicket {  get; set; }
    }

    public partial class CheckInMatchingWorldResponse : ResponseBase
    {
    }

    public partial class QueueMatchingRequest
    {

    }

    public partial class QueueMatchingResponse : ResponseBase
    {
    }
}
