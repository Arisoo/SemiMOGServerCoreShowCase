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
        public int rty { get; set; }
        public List<string> tags { get; set; }
    }

    public partial class QueueMatchingRequest
    {
        public int gameMode { get; set; }
    }

    public partial class QueueMatchingResponse : ResponseBase
    {
        public string rt { get; set; }
    }

    public partial class  MatchingTicketNotification : ResponseBase
    {
        public string room_ip { get; set; }
        public int room_port { get; set; }
        public string room_token { get; set; }
    }
}
