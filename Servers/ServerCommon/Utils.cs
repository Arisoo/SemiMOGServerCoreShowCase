using Amazon;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

// 충돌난걸 어쩔지 몰라 그냥 다 반영하고, 에러나면 관련자들 모아서 해결해 갈것
// <<<<<<< HEAD
// conflict test
// =======
// 수정 커밋전에 항상 fetch 테스트를 위한 커밋
// >>>>>>> remotes/origin/0.1.0

namespace ServerCommon
{
    public partial class Utils
    {
        /// <summary>
        /// 진짜 말그대로 Private ip만 얻어진다!!! 아마존 ec2 에서 테스ㅡ 했음
        /// </summary>
        /// <returns></returns>
        /// <exception cref="Exception"></exception>
        public static string GetLocalIPAddress()
        {
            var host = Dns.GetHostEntry(Dns.GetHostName());
            foreach (var ip in host.AddressList)
            {

                if (ip.AddressFamily == AddressFamily.InterNetwork)
                {
                    return ip.ToString();
                }

            }
            throw new Exception("No network adapters with an IPv4 address in the system!");
        }

        public static RegionEndpoint GetS3RegionEndPoint(string name)
        {
            Type type = typeof(RegionEndpoint); // MyClass is static class with static properties            
            foreach (var p in type.GetFields())
            {
                if (p.Name == name)
                {
                    return (RegionEndpoint)p.GetValue(null);
                }
            }
            return RegionEndpoint.APNortheast2;
        }

        public static Dictionary<string, string> langcodemaphive = new Dictionary<string, string>
        {
            {"ko", "kor"},
            {"ja", "jpn"},
            {"en", "eng"},
            {"zh-hans", "chs"},
            {"zh-hant", "cht"},
            {"de", "ger"},
            {"fr", "fre"},
            {"pt", "por"},
            {"ru", "rus"},
            {"id", "ind"},
            {"it", "itl"},
            {"th", "tha"},
            {"vi", "vtn"},

        };
    }
}
