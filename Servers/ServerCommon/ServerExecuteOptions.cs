using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon
{
    public partial class ServerExecuteOptions
    {
        public int Port { get; set; }
        public string ServerName { get; set; }
        public string DbConnection { get; set; }

        //--debug "true"
        public bool debug { get; set; }

        public string MatchMakerURL { get; set; } = "http://localhost:12001";
        public string RoomMakerURL { get; set; } = "http://localhost:11001";
    }
}
