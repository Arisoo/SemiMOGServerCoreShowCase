using Common.DTO;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Logging;
using ServerCommon;
using ServerCommon.DBMediator.Models;
using ServerCommon.Log;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon.Mvc
{
    /// <summary>
    /// swagger에서 public method를 쭉 파싱하기에, 특별한 경우가 아니면 protected로 선언
    ///     사실 Controller 공통 함수는 Controller 계층안에서만 쓰니깐
    /// </summary>
    public class MVCControllerBase : ControllerBase
    {

        protected readonly Microsoft.Extensions.Logging.ILogger _logger;
        protected HttpContext? httpcontext;
        protected List<useraction_common_log> uacloglist;

        public MVCControllerBase(Microsoft.Extensions.Logging.ILogger l)
        {
            _logger = l;
            HttpContextAccessor hca = new HttpContextAccessor();
            httpcontext = hca.HttpContext;
            uacloglist = httpcontext.Items[HTTPContextKey.UAC_LogList] as List<useraction_common_log>;
        }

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

        protected void SetUACHeader(useraction_common_log uac)
        {
            httpcontext.Items[HTTPContextKey.UAC_Header] = uac;
        }

        protected useraction_common_log CreateLeaderUAC(long accidx, UserActionLogCode code)
        {
            useraction_common_log uac = new useraction_common_log(accidx, code);
            SetUACHeader(uac);
            uacloglist.Add(uac);
            return uac;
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
