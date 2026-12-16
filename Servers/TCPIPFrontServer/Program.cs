using Grpc.Health.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Server.Network.Grpc;
using Server.Network.GRPC.MatchMakers;
using Server.SocketEngine;
using ServerCommon;
using TCPIPFrontServer.MatchMaker;

// tcpip 연결유지형으로 룸매칭을 중계하는 Gateway 형 서버
//  이 서버군에선 size, jsongstring 구조를 사용
//      이 서버군을 Websocket(SuperSocket 추천, HTTP 롱폴링은 비추)을 쓰는 예제는 배제
//  룸서버군에선 c/c++ struct marshalable MemoryPackable 패키지 사용
//  이 서버는 SAEA tcpip 구현 예제입니다.
//  성능보다는 호환성(웹)과 구현편의성을 추구한다면 SuperWebSocket을 사용하세요.

namespace TCPIPFrontServer
{
    
    internal class Program
    {
        public static ILogger? CommonLogger;
        public static IMatchQueueService? theMatchQueueService;
        static async Task Main(string[] args)
        {
            AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);
            AppDomain.CurrentDomain.UnhandledException += new UnhandledExceptionEventHandler(CrushReport.UnhandledException);

            // systemd, alb healthcheck 용으로 초경량 aspnetcore 사용
            //  mvc, route 등 부가적인 등록을 안하면 된다.
            var builder = WebApplication.CreateBuilder(args);
            var options = builder.Configuration.Get<ServerExecuteOptions>() ?? new ServerExecuteOptions();
            builder.Services.Configure<ServerExecuteOptions>(builder.Configuration);

            // todo args 로 포트번호 받아서 처리하도록
            int port = 8080;
            builder.WebHost.ConfigureKestrel(options =>
            {                
                options.ListenAnyIP(port);
            });

            // HealthCheck 서비스 등록 (MVC 의존성 X)
            builder.Services.AddHealthChecks();
            // linux systemd 제어기 사용
            builder.Host.UseSystemd();

            builder.Logging.AddLog4Net("log4net.config");

            #region gRPC
            var httpHandler = new SocketsHttpHandler
            {
                PooledConnectionIdleTimeout = Timeout.InfiniteTimeSpan,
                KeepAlivePingDelay = TimeSpan.FromSeconds(15),
                KeepAlivePingTimeout = TimeSpan.FromSeconds(5),
                EnableMultipleHttp2Connections = true
            };

            var matchMakerUrl = options.MatchMakerURL ?? "http://localhost:12001";

            builder.Services.AddSingleton<IMatchQueueService, MatchQueueService>();
            // 1. MatchMaker Client & HealthClient 등록
            builder.Services.AddGrpcClient<Health.HealthClient>(o => o.Address = new Uri(matchMakerUrl))
                .ConfigurePrimaryHttpMessageHandler(() => httpHandler);

            builder.Services.AddGrpcClient<MatchService.MatchServiceClient>(o => o.Address = new Uri(matchMakerUrl))
                .ConfigurePrimaryHttpMessageHandler(() => httpHandler);

            // 2. MatchMaker 세션 유지 및 Notification 수신 Worker 등록
            builder.Services.AddHostedService<MatchmakerReceiver>();
            #endregion
            var app = builder.Build();

            #region gRPC
            theMatchQueueService = app.Services.GetRequiredService<IMatchQueueService>();
            #endregion

            CommonLogger = app.Logger;

            // ALB HealthCheck 엔드포인트 매핑            
            //  이걸 써야 미들웨어 거치지 않고 처리가 되어서 간결해지고 빨리 짐
            app.UseHealthChecks("/healthcheck");

            AsyncSocketServer server = new AsyncSocketServer(
                (sock, buf) => new GatewayClientSession(sock, buf, Program.CommonLogger),Program.CommonLogger
                );
            server.Start(9999);

            CommonLogger.LogInformation($"server started - {DateTime.Now.ToString()}");

            // debug 명시 안되면 log4net 콘솔출력기 제거
            bool bdev = options.debug || Console.IsOutputRedirected || !Environment.UserInteractive;
            if (!bdev)
            {
                ServerCommon.Log.LogConfigUtil.RemoveConsoleAppender("ConsoleAppender");
            }

            await app.RunAsync();
        }
    }
}
