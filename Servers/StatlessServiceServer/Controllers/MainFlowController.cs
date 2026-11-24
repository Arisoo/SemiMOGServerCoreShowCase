using Microsoft.AspNetCore.Mvc;
using ServerCommon.CacheMediator;
using Common.DTO;
using ServerCommon.Mvc;

namespace StatlessServiceServer.Controllers
{
    [ApiController]
    [Route("api/main/")]
    public partial class MainFlowController : MVCControllerBase
    {
        private readonly ILogger<MainFlowController> reallogger;

        // redis
        // mysql
        public MainFlowController(ILogger<MainFlowController> logger, IHostEnvironment env) : base(logger)
        {
            reallogger = logger;
        }

        [HttpGet]
        [Route("v1/checkin")]
        public async Task<ActionResult<string>> CheckIn()
        {
            try
            {
                ContentsTicketResponse response = null;

                // 모든 자산을 db로 부터 가져와 건네준다.
                // 최초생성이면 초기지급을 한다.
                //  최초생성일 경우에 잠금을 한다.
                //using(var db = new Acc)

                return Ok(response);

            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}
