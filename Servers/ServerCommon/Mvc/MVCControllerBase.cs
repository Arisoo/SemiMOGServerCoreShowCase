using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Logging;
using ServerCommon;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon.Mvc
{
    [ApiController]
    [Route("api/")]
    public class MVCControllerBase : ControllerBase
    {

        protected readonly Microsoft.Extensions.Logging.ILogger _logger;

        public MVCControllerBase(Microsoft.Extensions.Logging.ILogger l) => _logger = l;

        protected AccountSessionEssentialInfo? GetAccountSessionEssentialInfo()
        {
            return HttpContext.Items[HTTPContextKey.AccountSessionEssentialInfo] as AccountSessionEssentialInfo;
        }

        protected long GetAccountID()
        {
            var asei = GetAccountSessionEssentialInfo();
            if (null == asei) return 0;
            return asei.AccountID;
        }

        public override OkObjectResult Ok([ActionResultObjectValue] object value)
        {

            return base.Ok(value);
        }

        public override BadRequestObjectResult BadRequest([ActionResultObjectValue] object error)
        {
            _logger.LogError("{0} - {1}", HttpContext.Request.Path.ToString(), Newtonsoft.Json.JsonConvert.SerializeObject(error));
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
