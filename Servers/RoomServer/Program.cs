using Grpc.Health.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RoomServer.DBMediators;
using RoomServer.UserClients;
using Server.SocketEngine;
using Server.SocketEngine.ClientSessions;
using ServerCommon;
using ServerCommon.CacheMediator;


/*
 룸서버 아키텍쳐 요점

1 실시간 MOBA 전용 Fast-Path 아키텍처
    SAEA + MemoryPack
    MOBA의 초저지연 요구사항에 맞춘 struct, switch 처리 구조 
    Zero-GC
    CPU 캐시 적중률 및 vtable 간접 호출 오버헤드 제거

2 gRPC 통한 서버 통신
    gRPC 스펙 예제를 보여주기 위함
    이부분도 1번에 초점을 맞추면 SAEA 기반으로 1번 기준으로 작성한 client-server 방식으로 교체
    
 
 */


namespace RoomServer
{
    public class Program
    {
        public static ILogger CommonLogger;

        public static string RoomIP = "127.0.0.1";
        public static int RoomPort = 19999;

        public static DBQueryExecutor theDBQueryExecutor = new DBQueryExecutor();
        public static async Task Main(string[] args)
        {
            // todo 자신의 public ip를 RoomIP에 대입(파라미터가 아니라, 자동처리 로직이 필요)

            AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);
            AppDomain.CurrentDomain.UnhandledException += new UnhandledExceptionEventHandler(CrushReport.UnhandledException);

            theDBQueryExecutor.Start();

            // systemd, alb healthcheck 용으로 초경량 aspnetcore 사용
            //  mvc, route 등 부가적인 등록을 안하면 된다.
            var builder = WebApplication.CreateBuilder(args);
            var options = builder.Configuration.Get<ServerExecuteOptions>() ?? new ServerExecuteOptions();
            builder.Services.Configure<ServerExecuteOptions>(builder.Configuration);

            // todo args 로 포트번호 받아서 처리하도록
            //  webhost for healthcheck
            int webport = 80;
            builder.WebHost.ConfigureKestrel(options =>
            {
                options.ListenAnyIP(webport);
            });

            // HealthCheck 서비스 등록 (MVC 의존성 X)
            builder.Services.AddHealthChecks();
            // linux systemd 제어기 사용
            builder.Host.UseSystemd();

            builder.Logging.AddLog4Net("log4net.config");

            #region gRPC
            // SocketsHttpHandler: HTTP/2 KeepAlive 설정 (좀비 커넥션 감지)
            var gRPCHttpHandler = new SocketsHttpHandler
            {
                PooledConnectionIdleTimeout = Timeout.InfiniteTimeSpan,
                KeepAlivePingDelay = TimeSpan.FromSeconds(15),
                KeepAlivePingTimeout = TimeSpan.FromSeconds(5),
                EnableMultipleHttp2Connections = true
            };

            // RoomMaker gRPC 클라이언트 및 Health 클라이언트 등록
            //  우선 client의 의미 자신(룸서버)에 붙는 클라이언트가 아니라, 자신이 RoomMaker에 대해 클라이언트 처리기를 등록하는 절차
            //  여기서 Client가 명칭된 클래스는 GRPC 에서 코드자동생성한다.
            var roommakerURL = options.RoomMakerURL ?? "http://127.0.0.1:11001";

            // healthcheck 송신기(요청기가 아님, 실제 요청및 호출은 RoomToMakerWork 에서 실행함)
            builder.Services.AddGrpcClient<Health.HealthClient>(o =>
            {
                o.Address = new Uri(roommakerURL);
            }).ConfigurePrimaryHttpMessageHandler(() => gRPCHttpHandler);

            // proto 에 정의한 service RoomMakerService 가 클래스를 자동으로 생성한다.
            //  csharp_namespace.servicename.servicename+Client 형태
            builder.Services.AddGrpcClient<Server.Network.Grpc.RoomMakerService.RoomMakerServiceClient>(o =>
            {
                o.Address = new Uri(roommakerURL);
            }).ConfigurePrimaryHttpMessageHandler(() => gRPCHttpHandler);

            // 2. 연결 관리 및 Bidi 세션을 유지하는 BackgroundService 등록
            builder.Services.AddHostedService<RoomMakerReceiver>();

            #endregion

            var app = builder.Build();

            CommonLogger = app.Logger;

            // ALB HealthCheck 엔드포인트 매핑            
            //  이걸 써야 미들웨어 거치지 않고 처리가 되어서 간결해지고 빨리 짐
            app.UseHealthChecks("/healthcheck");


            AsyncSocketServer server = new AsyncSocketServer(
                (sock, buf) => new RoomClientSession(sock, buf, Program.CommonLogger), Program.CommonLogger
                );
            server.Start(RoomPort);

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

            TypedBinarySession.StartHealthCheck(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30));

            await app.RunAsync();
        }
    }
}
