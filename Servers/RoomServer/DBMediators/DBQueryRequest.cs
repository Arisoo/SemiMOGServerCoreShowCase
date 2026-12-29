using Common.DTO.GameRoom;
using RoomServer.UserClients;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace RoomServer.DBMediators
{
    public abstract partial class DBQueryRequest
    {
        public abstract Task ProcessAsync();
    }

    public abstract partial class LongTaskResult
    {
        public abstract void Process();
    }
}
