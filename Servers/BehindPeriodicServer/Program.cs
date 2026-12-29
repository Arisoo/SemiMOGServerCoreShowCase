
using BehindPeriodicServer.Workers;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.OpenApi.Models;
using Newtonsoft.Json.Converters;
using ServerCommon;
using ServerCommon.CacheMediator;

namespace BehindPeriodicServer
{

    public class Program
    {
        public static ILogger CommonLogger;
        public static async Task Main(string[] args)
        {
            var sss = string.Format("{0:D4}", 123);
            AppDomain.CurrentDomain.UnhandledException += new UnhandledExceptionEventHandler(CrushReport.UnhandledException);

            var builder = WebApplication.CreateBuilder(args);
            var options = builder.Configuration.Get<ServerExecuteOptions>() ?? new ServerExecuteOptions();
            builder.Services.Configure<ServerExecuteOptions>(builder.Configuration);

            builder.Services.AddControllers();

            // Add services to the container.
            // 직접 이렇게 호출하면 swagger launchSettings.json 등을 통과 못하니, swagger test 가 완료된뒤 처리할것
            int port = 5555; // 2중화를 통해 alive-ready 이중화를 위함
            builder.WebHost.UseUrls($"http://*:{port}");

            // behindperiodic 서버를 Active-Standby 이중화 활경우 ALB 헬스체 uri 가 필요, 그래서 aspnetcore app으로 작성
            builder.Services.AddHealthChecks();

            builder.Services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();


            builder.Services.AddHttpLogging(httpLogging =>
            {
                httpLogging.LoggingFields = HttpLoggingFields.All;
                //httpLogging.LoggingFields -= HttpLoggingFields.ResponseBody;
                httpLogging.RequestHeaders.Add("Request-Header-Demo");
                //httpLogging.ResponseHeaders.Add("Response-Header-Demo");
                httpLogging.MediaTypeOptions.
                AddText("application/javascript");
                //httpLogging.RequestBodyLogLimit = 4;
                //httpLogging.ResponseBodyLogLimit = 40;                
            });

            builder.Services.AddControllers().AddNewtonsoftJson(jsonOptions =>
            {
                jsonOptions.SerializerSettings.Converters.Add(new StringEnumConverter());
            });

            builder.Services.AddSwaggerGen(c =>
            {
                c.SwaggerDoc("v1", new OpenApiInfo { Title = "BehindPeriodic", Version = "v1" });
            });

            builder.Logging.AddLog4Net("log4net.config");

            builder.Services.AddHostedService<TicketingWorker>();

            var app = builder.Build();

            CommonLogger = app.Logger;
            ///

            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
                app.UseSwagger();
                app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "BehindPeriodic v1"));
            }

            app.UseForwardedHeaders(new ForwardedHeadersOptions
            {
                ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
            });

            app.UseRouting();
            app.UseHealthChecks("/healthcheck");

            app.UseHttpLogging();


            // 이 미들웨어를 쓰면 안된다...
            //app.UseMiddleware<HttpLoggingMiddleware>();
            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();
            });

            #region 부가적인 자체 클래스들

            // 발생한 예외는 호출측에서 받고 UnhandledExceptionEventHandler 로 빠지고, 프로세스는 종료됨

            CommonLogger.LogInformation($"Load Server and Service Configurations");
            // redis, mysql
            await ConfigHolder.Load("server=127.0.0.1; port=3306; database=wg_config; uid=root; pwd=Qweasd1@; AllowUserVariables=true; Pooling=false; AllowPublicKeyRetrieval=True;SSLMode=Disabled; ConnectionTimeout=60;");

            CommonLogger.LogInformation($"Init-Connect Token-Redis-Shards");


            await LoginTokenShards.InitializeAsync(CommonLogger, ConfigHolder.logintokenredis_Dblists);
            await IssueWaitingShards.InitializeAsync(CommonLogger, ConfigHolder.issuewaitingredis_Dblists);

            #endregion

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
