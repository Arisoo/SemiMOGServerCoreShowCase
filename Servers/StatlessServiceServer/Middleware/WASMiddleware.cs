using ServerCommon;
using ServerCommon.CacheMediator;
using ServerCommon.DBMediator.Models;
using ServerCommon.Exceptions;
using ServerCommon.Log;
using ServerCommon.Mvc;

namespace StatlessServiceServer.Middleware
{
    public class WASMiddleware
    {
        private readonly RequestDelegate m_next;
        private readonly Microsoft.Extensions.Logging.ILoggerFactory logger;

        public WASMiddleware(RequestDelegate next,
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

                // [보완 3] 헤더 존재 여부 및 ContentsTicket 숫자 검증 (long.TryParse)
                if (!context.Request.Headers.TryGetValue(HTTPRequestHeaderKey.LoginToken, out var loginToken) ||
                    !context.Request.Headers.TryGetValue(HTTPRequestHeaderKey.ContentsTicket, out var contentsTicketStr) ||
                    !long.TryParse(contentsTicketStr, out long contentsTicket))
                {
                    throw new SessionExpireException();
                }

                var asinfo = await TokenManager.ValidLogInTokenAsync(loginToken.ToString(), contentsTicket);
                if(null == asinfo) throw new SessionExpireException();

                accountSessionEssentialInfo.AccountID = asinfo.accidx;
                accountSessionEssentialInfo.maindbid = asinfo.maindbid;
                accountSessionEssentialInfo.gamedbid = asinfo.gamedbid;

                // 요청당 원자로그가 많을 수 있으니 충분히 예약해 둔다.
                context.Items[HTTPContextKey.UAC_LogList] = new List<useraction_common_log>(50);

                // 실제 routing 호출
                //  예: 컨트롤러 메소드
                await m_next(context);

                // 로깅등의 사후 처리를 진행
                if (context.Items.ContainsKey(HTTPContextKey.UAC_LogOK)) LoggingOnHTTPContext.PostFuncAsync(context, env, Program.CommonLogger);
            }
            catch(SessionExpireException e)
            {
                // [보완 4] 이미 응답이 시작되지 않은 경우에만 상태 코드 설정
                if (!context.Response.HasStarted)
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    context.Response.ContentType = "text/plain; charset=utf-8";
                    await context.Response.WriteAsync("Session Expire, Need Login");
                }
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
