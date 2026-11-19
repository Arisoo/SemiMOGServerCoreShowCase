using ServerCommon;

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
            string guid = Guid.NewGuid().ToString();
            
            try
            {
                // client ip address
                string clientIp;

                // ALB 가 중계하는 경우
                if (context.Request.Headers.ContainsKey("X-Forwarded-For"))
                {
                    clientIp = context.Request.Headers["X-Forwarded-For"];
                }
                else
                {
                    clientIp = context.Connection.RemoteIpAddress.ToString();
                }
                context.Items["clientIp"] = clientIp;
                                
                // 실제 routing 호출
                //  예: 컨트롤러 메소드
                await m_next(context);

                
            }
            catch (Exception e)
            {
                string url = "";
                try
                {
                    url = context.Request.Path.ToString();
                }
                catch (Exception ex)
                {

                }
                CrushReport.Write("UE", $"url:[{url}] , msg:[{e.Message}]", e);
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                await context.Response.WriteAsync(e.Message);
            }
        }

    }
}
