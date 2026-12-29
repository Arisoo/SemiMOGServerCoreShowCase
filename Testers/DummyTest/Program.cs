using Common.DTO;
using Common.DTO.GatewayServer;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DummyTest
{
    internal class Program
    {
        public static LogInResponse? logininfo;
        public static ContentsTicketResponse? ctr;
        public static MatchingTicketNotification? mfn;
        public enum State
        {
            Auth,
            WaitMatch,
            Room,
        }
        public static State state;
        static async Task Main(string[] args)
        {
            // args => tokenname
            if (args.Length == 0) 
            {
                Console.WriteLine("[use] dummytest.exe tokenname");
                return;
            }
            // 1. auth - post http://127.0.0.1:5000/login
            var logininfo = await LoginAsync(args[0], "test");

            // 2. contentsticket - post http://127.0.0.1:5000/contentsticket/{logintoken}/{prevwaitnumber:long}
            
            while (true)
            {
                ctr = await GetContentsTicketAsync(logininfo.session_token, ctr != null ? ctr.waitnumber : 0);
                if (!ctr.bwaiting) break;

                await Task.Delay((int)ctr.nextreq_delay_ms);
            }

            // 9999
            // 3. connect GatewayServer for MatchMaking

            // matchmaking phase
            {
                MatchMakerProxy mmp = new MatchMakerProxy();
                await mmp.Connect("127.0.0.1", 9999);

                await mmp.CheckInMatchingWorld(logininfo.session_token, ctr.contentsticket);

                state = State.WaitMatch;

                while(State.WaitMatch == state)
                {
                    await Task.Delay(100);
                }

                mmp.Close();
                mmp = null;
            }

            await Task.Delay(1000);
            // room phase
            DummyRoomPlayerWorker roomPlayerWorker = new DummyRoomPlayerWorker();
            roomPlayerWorker.accidx = logininfo.accidx;
            roomPlayerWorker.contentsTicket = ctr.contentsticket;
            roomPlayerWorker.loginToken = logininfo.session_token;
            roomPlayerWorker.matchinfo = mfn;

            await roomPlayerWorker.RunAsync();
        }

        static async Task<LogInResponse?> LoginAsync(string username, string password)
        {
            string url = "http://127.0.0.1:5000/api/v1/auth/login";

            // 추가 클래스 없이 익명 객체로 요청 Payload 구성
            var requestPayload = new LogInRequest { credential_pwd = password, credential_token = username, ctype = "idpwd" };

            string resbody = await HTTP_POSTAsync(url, System.Text.Json.JsonSerializer.Serialize(requestPayload));
            var res = System.Text.Json.JsonSerializer.Deserialize<LogInResponse?>(resbody);
            return res;
        }

        //contentsticket/{logintoken}/{prevwaitnumber:long}
        static async Task<ContentsTicketResponse?> GetContentsTicketAsync(string logintoken, long prevnumber)
        {
            string url = $"http://127.0.0.1:5000/api/v1/auth/contentsticket/{logintoken}/{prevnumber}";


            string resbody = await HTTP_POSTAsync(url, "");
            var res = System.Text.Json.JsonSerializer.Deserialize<ContentsTicketResponse?>(resbody);
            return res;
        }

        static async Task<string> HTTP_POSTAsync(string url, string requestBody)
        {
            await Task.Delay(1);
            using HttpClient httpClient = new()
            {
                Timeout = TimeSpan.FromSeconds(10)
            };

            try
            {
                Console.WriteLine($"[POST] {url}");

                Console.WriteLine($"[POST] {url}");
                Console.WriteLine($"Request Body:\n{requestBody}");

                using StringContent requestContent = new(requestBody, Encoding.UTF8, "application/json");

                // 호출 블록 내에서 요청 및 string 응답 수신 완료
                using HttpResponseMessage response = await httpClient.PostAsync(url, requestContent);
                string responseBody = await response.Content.ReadAsStringAsync();

                Console.WriteLine($"Status: {(int)response.StatusCode} ({response.StatusCode})");
                Console.WriteLine($"Response Body:\n{responseBody}");

                return responseBody;
            }
            catch (HttpRequestException ex)
            {
                Console.WriteLine($"[HTTP Error] {ex.Message}");
            }
            catch (TaskCanceledException ex)
            {
                Console.WriteLine($"[Timeout/Canceled] {ex.Message}");
            }
            catch (JsonException ex)
            {
                Console.WriteLine($"[JSON Parse Error] {ex.Message}");
            }

            return string.Empty;
        }
    }
}
