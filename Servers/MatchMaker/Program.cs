using Grpc.Health.V1;
using MatchMaker.MatchingWorkers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Server.Network.Grpc;
using Server.Network.GRPC.MatchMakers;
using Server.SocketEngine;
using ServerCommon;
using ServerCommon.CacheMediator;

// MatchMaker는 gRPC 서버 이면서 RoomMaker gRPC client도 써야 함

namespace MatchMaker
{
    public class Program
    {
        public static ILogger? CommonLogger;
        public static MatchingWorker? theMatchingWorker;
        public static async Task Main(string[] args)
        {
            AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);
            AppDomain.CurrentDomain.UnhandledException += new UnhandledExceptionEventHandler(CrushReport.UnhandledException);

            // systemd, alb healthcheck 용으로 초경량 aspnetcore 사용
            //  mvc, route 등 부가적인 등록을 안하면 된다.
            var builder = WebApplication.CreateBuilder(args);
            var options = builder.Configuration.Get<ServerExecuteOptions>() ?? new ServerExecuteOptions();
            builder.Services.Configure<ServerExecuteOptions>(builder.Configuration);

            // todo args 로 포트번호 받아서 처리하도록
            int port = 12001;
            builder.WebHost.ConfigureKestrel(options =>
            {
                options.ListenAnyIP(port, listenOptions =>
                {
                    listenOptions.Protocols = HttpProtocols.Http2;
                });
            });

            // HealthCheck 서비스 등록 (MVC 의존성 X)
            builder.Services.AddHealthChecks();
            // linux systemd 제어기 사용
            builder.Host.UseSystemd();

            builder.Logging.AddLog4Net("log4net.config");

            #region gRPC
            // 1. gRPC 서버 및 자체 헬스체크 등록
            builder.Services.AddGrpc();
            builder.Services.AddGrpcHealthChecks()
                .AddCheck("", () => Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Healthy());
            builder.Services.AddSingleton<MatchMakerServiceImpl>();

            // 2. HTTP/2 KeepAlive Handler
            var httpHandler = new SocketsHttpHandler
            {
                PooledConnectionIdleTimeout = Timeout.InfiniteTimeSpan,
                KeepAlivePingDelay = TimeSpan.FromSeconds(15),
                KeepAlivePingTimeout = TimeSpan.FromSeconds(5),
                EnableMultipleHttp2Connections = true
            };

            // 3. RoomMaker 대상 gRPC Client 등록
            var roomMakerUrl = builder.Configuration["RoomMaker:Url"] ?? "http://127.0.0.1:11001";

            builder.Services.AddGrpcClient<Health.HealthClient>("RoomMakerHealth", o => o.Address = new Uri(roomMakerUrl))
                .ConfigurePrimaryHttpMessageHandler(() => httpHandler);

            builder.Services.AddGrpcClient<RoomMakerService.RoomMakerServiceClient>(o => o.Address = new Uri(roomMakerUrl))
                .ConfigurePrimaryHttpMessageHandler(() => httpHandler);

            // 4. RoomMaker 연결 헬스체크및 연결 복구 워커
            builder.Services.AddHostedService<RoomMakerConnectionWorker>();

            #endregion

            builder.Services.AddSingleton<MatchingWorker>();
            builder.Services.AddHostedService(sp => sp.GetRequiredService<MatchingWorker>());

            var app = builder.Build();

            #region gRPC
            // 5. 엔드포인트 매핑
            app.MapGrpcService<MatchMakerServiceImpl>();
            app.MapGrpcHealthChecksService();
            #endregion

            theMatchingWorker = app.Services.GetRequiredService<MatchingWorker>();


            CommonLogger = app.Logger;

            // ALB HealthCheck 엔드포인트 매핑            
            //  이걸 써야 미들웨어 거치지 않고 처리가 되어서 간결해지고 빨리 짐
            app.UseHealthChecks("/healthcheck");

            #region 부가적인 자체 클래스들


            // 발생한 예외는 호출측에서 받고 UnhandledExceptionEventHandler 로 빠지고, 프로세스는 종료됨

            CommonLogger.LogInformation($"Load Server and Service Configurations");
            // redis, mysql
            await ConfigHolder.Load("server=127.0.0.1; port=3306; database=wg_config; uid=root; pwd=Qweasd1@; AllowUserVariables=true; Pooling=false; AllowPublicKeyRetrieval=True;SSLMode=Disabled; ConnectionTimeout=60;");

            CommonLogger.LogInformation($"Init-Connect Token-Redis-Shards");

            // 컨텐츠 담당 서버는 IssueRedis에 접근하면 안된다.

            await LoginTokenShards.InitializeAsync(CommonLogger, ConfigHolder.logintokenredis_Dblists);

            #endregion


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