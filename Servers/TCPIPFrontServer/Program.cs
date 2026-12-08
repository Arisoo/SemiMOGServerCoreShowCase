using Server.SocketEngine;

// tcpip 연결유지형으로 룸매칭을 중계하는 Gateway 형 서버
//  이 서버군에선 size, jsongstring 구조를 사용
//      이 서버군을 Websocket(SuperSocket 추천, HTTP 롱폴링은 비추)을 쓰는 예제는 배제
//  룸서버군에선 c/c++ struct marshalable MemoryPackable 패키지 사용

namespace TCPIPFrontServer
{
    
    internal class Program
    {
        static async Task Main(string[] args)
        {

            AsyncSocketServer server = new AsyncSocketServer(
                (sock, buf) => new GatewaySession(sock, buf)
                );
            server.Start(9999);

            Console.WriteLine($"server started - {DateTime.Now.ToString()}");
            while (true)
            {
                Console.WriteLine($"type exit [enter] to exit");
                string cmd = Console.ReadLine();
                if (cmd == "exit") 
                { 
                    Environment.Exit(0); 
                    return; 
                }
                await Task.Delay(10);
            }
        }
    }
}
