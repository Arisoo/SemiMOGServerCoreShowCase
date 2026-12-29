using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MatchMaker.MatchingWorkers
{
    public class QueuedPlayer
    {
        public long PlayerId { get; set; }
        public long Mmr { get; set; }
        public string GatewayId { get; set; } = string.Empty;
        public string MatchTicketId { get; set; } = string.Empty;
        public long SessionId { get; set; }
        public DateTime EnqueuedAt { get; set; } = DateTime.UtcNow;
    }
}
