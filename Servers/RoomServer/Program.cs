using Grpc.Health.V1;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using ServerCommon;

namespace RoomServer
{
    public class Program
    {
        public static ILogger CommonLogger;

        public static string RoomIP = "127.0.0.1";
        public static int RoomPort = 19999;

        public static async Task Main(string[] args)
        {
            // todo 자신의 public ip를 RoomIP에 대입(파라미터가 아니라, 자동처리 로직이 필요)

            AppContext.SetSwitch("System.Net.Http.SocketsHttpHandler.Http2UnencryptedSupport", true);
            AppDomain.CurrentDomain.UnhandledException += new UnhandledExceptionEventHandler(CrushReport.UnhandledException);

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
