using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Server.Network.GRPC.MatchMakers
{
    public enum GameMode
    {
        Normal = 0,
        Ranked = 1,
        Aram = 2
    }

    public class MatchMakerEndpointConfig
    {
        public GameMode Mode { get; set; }
        public string ServerId { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
    }

    public class MatchMakerClusterOptions
    {
        public List<MatchMakerEndpointConfig> Endpoints { get; set; } = new();
    }
}
