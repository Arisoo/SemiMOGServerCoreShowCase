using AuthServer.Middleware;
using ServerCommon;
using ServerCommon.CacheMediator;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.OpenApi.Models;
using Newtonsoft.Json.Converters;
using StackExchange.Redis;

namespace AuthServer
{
    /// <summary>
    /// Program에 필요한 글로벌 변수들을 홀더해 놓는다.
    ///     따라서 최상위문 보다느 Program.Main 을 쓰는것이 유용하다.
    /// </summary>
    public partial class Program
    {
        public static ILogger CommonLogger;
        public static async Task Main(string[] args)
        {            
            AppDomain.CurrentDomain.UnhandledException += new UnhandledExceptionEventHandler(CrushReport.UnhandledException);

            var builder = WebApplication.CreateBuilder(args);
            var options = builder.Configuration.Get<ServerExecuteOptions>() ?? new ServerExecuteOptions();
            builder.Services.Configure<ServerExecuteOptions>(builder.Configuration);

            builder.Services.AddControllers();

            // 직접 이렇게 호출하면 swagger launchSettings.json 등을 통과 못하니, swagger test 가 완료된뒤 처리할것
            int port = 5000;
            builder.WebHost.UseUrls($"http://*:{port}");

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
                c.SwaggerDoc("v1", new OpenApiInfo { Title = "AuthServer", Version = "v1" });
            });

            builder.Logging.AddLog4Net("log4net.config");

            // linux systemd 제어기 사용
            builder.Host.UseSystemd();

            var app = builder.Build();

            CommonLogger = app.Logger;
            ///

            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
                app.UseSwagger();
                app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "AuthServer v1"));
            }

            app.UseForwardedHeaders(new ForwardedHeadersOptions
            {
                ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
            });

            app.UseRouting();
            app.UseHealthChecks("/healthcheck"); // 명시하면 미들웨어를 타지 않음, 그렇지 않으면 mvc controller로 구현하는식으로 감

            app.UseHttpLogging();



            app.UseMiddleware<AuthenticationMiddleware>();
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