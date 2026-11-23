using Microsoft.AspNetCore.Mvc;
using ServerCommon.CacheMediator;
using ServerCommon.DTO;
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


                return Ok(response);

            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}
