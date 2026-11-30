using ServerCommon;
using ServerCommon.DBMediator.Contexts;
using ServerCommon.DBMediator.Contexts.LogDB;
using ServerCommon.DBMediator.Models;
using ServerCommon.Log;
using ServerCommon.Mvc;
using System.Text;

namespace AuthServer.Middleware
{
    public class AuthenticationMiddleware
    {
        private readonly RequestDelegate m_next;
        private readonly Microsoft.Extensions.Logging.ILoggerFactory logger;

        public AuthenticationMiddleware(RequestDelegate next,
            Microsoft.Extensions.Logging.ILoggerFactory logger)
        {
            m_next = next;
            this.logger = logger;
        }

        /// <summary>
        /// controller의 API 호출을 앞뒤로 감싸는 처리
        ///     파라미터에 필요한 의존성(레퍼런서)을 정의 하면 된다.
        /// </summary>
        /// <param name="context"></param>
        /// <param name="env"></param>
        /// <returns></returns>
        public async Task InvokeAsync(HttpContext context, IHostEnvironment env)
        {

            try
            {
                var accountSessionEssentialInfo = new AccountSessionEssentialInfo();

                // [보완 2] ALB IP 체인 파싱 및 RemoteIpAddress 널 방어
                if (context.Request.Headers.TryGetValue(HTTPRequestHeaderKey.ALB_IP_Forward, out var forwardedIp))
                {
                    // "ClientIP, Proxy1" 중 가장 첫 번째 클라이언트 실제 IP 추출
                    accountSessionEssentialInfo.ClientIP = forwardedIp.ToString().Split(',')[0].Trim();
                }
                else
                {
                    accountSessionEssentialInfo.ClientIP = context.Connection.RemoteIpAddress?.ToString() ?? "0.0.0.0";
                }

                context.Items[HTTPContextKey.AccountSessionEssentialInfo] = accountSessionEssentialInfo;
                // auth 단의 요청당 원자로그는 많지 않으니 10개만 예약해둔다.
                context.Items[HTTPContextKey.UAC_LogList] = new List<useraction_common_log>(10);


                // 실제 routing 호출
                //  예: 컨트롤러 메소드
                await m_next(context);

                // 로깅등의 사후 처리를 진행, 만일 로깅만 하는 경우라면 분기 조차도 검증, 대기 완료 필요 없다.
                if (context.Items.ContainsKey(HTTPContextKey.UAC_LogOK)) LoggingOnHTTPContext.PostFuncAsync(context, env, Program.CommonLogger);

            }
            catch (Exception e)
            {
                string url = context.Request.Path.Value ?? string.Empty;
                CrushReport.Write("UE", $"url:[{url}] , msg:[{e.Message}]", e);

                if (!context.Response.HasStarted)
                {
                    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                    context.Response.ContentType = "text/plain; charset=utf-8";

                    // 운영(Production) 환경에서는 내부 에러 상세 노출을 숨겨 보안 강화
                    string errorMsg = env.IsDevelopment() ? e.Message : "Internal Server Error";
                    await context.Response.WriteAsync(errorMsg);
                }
            }
        }



    }
}
