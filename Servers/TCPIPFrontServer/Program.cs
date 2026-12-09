using log4net;
using log4net.Config;
using Server.SocketEngine;
using ServerCommon;
using System.Reflection;

// tcpip 연결유지형으로 룸매칭을 중계하는 Gateway 형 서버
//  이 서버군에선 size, jsongstring 구조를 사용
//      이 서버군을 Websocket(SuperSocket 추천, HTTP 롱폴링은 비추)을 쓰는 예제는 배제
//  룸서버군에선 c/c++ struct marshalable MemoryPackable 패키지 사용

namespace TCPIPFrontServer
{
    
    internal class Program
    {
        public static readonly ILog CommonLogger = LogManager.GetLogger("CommonLogger");

        private static void InitLogger()
        {
            var logRepo = LogManager.GetRepository(Assembly.GetEntryAssembly()!);
            var configFile = new FileInfo(Path.Combine(AppContext.BaseDirectory, "log4net.config"));

            if (!configFile.Exists)
            {
                Console.WriteLine($"[Error] log4net config file not found: {configFile.FullName}");
                return;
            }

            // 설정 파일 로드 (Watch = true: 실행 중 xml 수정 시 실시간 반영)
            XmlConfigurator.Configure(logRepo, configFile);

            // 프로세스 강제 종료(SIGINT, Ctrl+C 등) 시에도 로그 파일 버퍼를 비우도록 핸들러 등록
            AppDomain.CurrentDomain.ProcessExit += (_, _) => LogManager.Shutdown();
        }
        static async Task Main(string[] args)
        {
            AppDomain.CurrentDomain.UnhandledException += new UnhandledExceptionEventHandler(CrushReport.UnhandledException);

            // mainlogger, SuperWebSocket을 쓰면 ConfigureLogging에서 오는 loggingBuilder.AddLog4Net() 이지만,
            //  여긴 pure netcore console app 이니
            InitLogger();

            AsyncSocketServer server = new AsyncSocketServer(
                (sock, buf) => new GatewaySession(sock, buf)
                );
            server.Start(9999);

            CommonLogger.Info($"server started - {DateTime.Now.ToString()}");

            // 실서비스 환경이거나 백그라운드 구동 감지 시 콘솔 Appender 제거
            bool bdev = args.Contains("--debug") || Console.IsOutputRedirected || !Environment.UserInteractive;

            if (!bdev)
            {
                ServerCommon.Log.LogConfigUtil.RemoveConsoleAppender("ConsoleAppender");
            }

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
