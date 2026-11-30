using Common.DTO;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Logging;
using ServerCommon;
using ServerCommon.DBMediator.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon.Mvc
{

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

        /// <summary>
        /// Ok 로 호출하는 경우 
        /// </summary>
        /// <param name="value">반드시 ResponseBase 계층 클래스 인스턴스여야 함!!</param>
        /// <returns></returns>
        public override OkObjectResult Ok([ActionResultObjectValue] object value)
        {            
            switch (value)
            {                
                case ResponseBase rb:
                    {
                        var asei = GetAccountSessionEssentialInfo();
                        if (null != asei)
                        {
                            asei.rtCode = rb.errorcode;
                            // error 일때 loglist 를 비우자.
                            if(asei.rtCode == (int)ErrorCode.Success)
                            {
                                SetUACLogOn();
                            }
                            else
                            {
                                RemoveUACLogs();
                            }
                        }
                    }
                    break;
            }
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

        protected void SetUACLogOn()
        {
            HttpContextAccessor hca = new HttpContextAccessor();
            var hc = hca.HttpContext;
            // uac_logging_ok 셋팅해서 post logging이 일어나게
            hc.Items[HTTPContextKey.UAC_LogOK] = true;
        }

        protected void RemoveUACLogs()
        {
            HttpContextAccessor hca = new HttpContextAccessor();
            var context = hca.HttpContext;
            if (!context.Items.TryGetValue(HTTPContextKey.UAC_LogList, out var rawList) ||
            rawList is not List<useraction_common_log> uacloglist ||
            uacloglist.Count == 0)
            {
                return;
            }

            context.Items.Remove(HTTPContextKey.UAC_LogList);
        }
    }
}
