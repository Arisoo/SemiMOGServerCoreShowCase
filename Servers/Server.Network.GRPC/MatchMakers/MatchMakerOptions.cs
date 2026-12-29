using Common;

namespace Server.Network.GRPC.MatchMakers
{
    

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
