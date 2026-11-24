using Microsoft.AspNetCore.Mvc;
using ServerCommon.CacheMediator;
using Common.DTO;
using ServerCommon.Mvc;
using ServerCommon.DBMediator.Contexts;
using ServerCommon;

namespace StatlessServiceServer.Controllers
{
    [ApiController]
    [Route("api/main/")]
    public partial class MainFlowController : _ControllerBase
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
                CheckInResponse response = new();
                var asei = GetAccountSessionEssentialInfo();
                var gamedbinfo = ConfigHolder.GetAccountPropDBInfo(asei.gamedbid);

                // 모든 자산을 db로 부터 가져와 건네준다.                
                using (var db = new GameDBContext(gamedbinfo.primedbconnectionstring))
                using(var tran = await db.BeginTranAsync(System.Data.IsolationLevel.ReadCommitted))
                {
                    var memberinfo = await db.account_prime_props_GetLockAsync(asei.AccountID, tran);
                    if (null == memberinfo)
                    {
                        // todo 최초생성이면 초기지급-데이터테이블을 토대로 초기지급을 한다.
                    }

                    await tran.CommitAsync();

                    // 잠금은 풀고 자산들을 모조로 가져 온다.
                    response.finances = await db.finances_GetListAsync(asei.AccountID, null);
                }

                return Ok(response);

            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}
