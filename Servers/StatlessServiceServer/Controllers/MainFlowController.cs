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

        public MainFlowController(ILogger<MainFlowController> logger, IHostEnvironment env) : base(logger)
        {
            reallogger = logger;
        }

        [HttpPost]
        [Route("v1/checkin")]
        public async Task<ActionResult<CheckInResponse>> CheckIn()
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
                    // rule - 티켓팅 통과후 모든 실제 요청은 항상 account_prime_props_GetLockAsync 을 통해 1계정-1트랜잭션-동시성 원칙을 준수할 것!
                    //  only-read or dirty-read 경우는 제외
                    //  only-read는 요청응답으로 엄격하게 동기화하기에 불필요
                    //      그외는 only-read가 아니라 수정이 발생하는 refresh에 해당됨
                    var memberinfo = await db.account_prime_props_GetLockAsync(asei.AccountID, tran);
                    if (null == memberinfo)
                    {
                        // todo 최초생성이면 초기지급-데이터테이블을 토대로 초기지급을 한다.
                    }
                    await tran.CommitAsync();

                    // 잠금은 풀고 자산들을 모조로 가져 온다.
                    //  1계정-1트랜잭션-동시성 원칙에 위배되지만, 순수 읽기성 및 dirty-read가 무관한 경우, 무엇보다도 모든 자산은 서버데이터를 신뢰해서 처리함
                    //  처리량이 많기에 잠금/트랜잭션 유지하지 않는다.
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
