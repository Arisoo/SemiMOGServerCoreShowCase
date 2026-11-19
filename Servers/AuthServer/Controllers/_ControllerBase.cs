using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using System.Text;

namespace AuthServer.Controllers
{
    [ApiController]
    [Route("api/")]
    public class AuthControllerBase : ControllerBase
    {        
        
        protected readonly ILogger _logger;
        protected HttpContext httpcontext;

        public AuthControllerBase(ILogger l)
        {
            _logger = l;
            HttpContextAccessor hca = new HttpContextAccessor();
            httpcontext = hca.HttpContext;

        }

        protected string GetClientIP()
        {
            var str = httpcontext.Items["clientIp"] as string;
            return str;
        }

        public override OkObjectResult Ok([ActionResultObjectValue] object value)
        {        
            HttpContextAccessor hca = new HttpContextAccessor();
            var httpcontext = hca.HttpContext;
            return base.Ok(value);
        }

        public override BadRequestObjectResult BadRequest([ActionResultObjectValue] object error)
        {        
            _logger.LogError("{0} - {1}", httpcontext.Request.Path.ToString(), Newtonsoft.Json.JsonConvert.SerializeObject(error));
            return base.BadRequest(error);
        }

        public override ObjectResult StatusCode([ActionResultStatusCode] int statusCode, [ActionResultObjectValue] object value)
        {         
            return base.StatusCode(statusCode, value);
        }

        public override NotFoundObjectResult NotFound([ActionResultObjectValue] object value)
        {         
            return base.NotFound(value);
        }
    }
}