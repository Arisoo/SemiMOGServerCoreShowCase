using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon.Log
{
    public enum UserActionLogCode
    {
        None = 0,
        LogIn,
        LogInNew,
        LogOut,

        CheckIn = 200001,
        CheckInFirst,

        Shop_0_Start = 400000,
        Shop_BuyGoldWithJewel,

        Shop_Z_End = 499999,

        Matching_Start = 400000,
        Matching_CheckIn,
        Matching_Queue,
    }
}
