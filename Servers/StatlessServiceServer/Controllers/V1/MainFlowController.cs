using Asp.Versioning;
using Common.DTO;
using Microsoft.AspNetCore.Mvc;
using MySql.Data.MySqlClient;
using ServerCommon;
using ServerCommon.DBMediator.Contexts.GameDB;
using ServerCommon.DBMediator.Models;
using ServerCommon.Exceptions;
using ServerCommon.Log;

namespace StatlessServiceServer.Controllers.V1
{
    [ApiController]
    //[ApiVersion("1.0")]
    //[Route("api/v{version:apiVersion}/main")]
    [Route("api/v1/main")]
    public partial class MainFlowController : _ControllerBase
    {
        private readonly ILogger<MainFlowController> reallogger;

        public MainFlowController(ILogger<MainFlowController> logger, IHostEnvironment env) : base(logger)
        {
            reallogger = logger;
        }

        [HttpPost]
        [Route("checkin")]
        public async Task<ActionResult<CheckInResponse>> CheckIn()
        {
            try
            {
                CheckInResponse response = new();
                var asei = GetAccountSessionEssentialInfo();
                var gamedbinfo = ConfigHolder.GetAccountPropDBInfo(asei.gamedbid);

                // 모든 자산을 db로 부터 가져와 건네준다.
                //  한번에 다 보내기에 많은 자산은 요약 정보만 건네주고, 추후 클라이언트가 요청한다
                //  GetInventoryRequest(pageno), GetStashRequest(stashid) 식으로
                using (var db = new GameDBContext(gamedbinfo.primedbconnectionstring))
                using(var tran = await db.BeginTranAsync(System.Data.IsolationLevel.ReadCommitted))
                {
                    useraction_common_log uac = new useraction_common_log(asei.AccountID);
                    SetUACHeader(uac);                    
                    uacloglist.Add(uac);

                    // rule - 티켓팅 통과후 모든 실제 요청은 항상 account_prime_props_GetLockAsync 을 통해 1계정-1트랜잭션-동시성 원칙을 준수할 것!
                    //  only-read or dirty-read 경우는 제외
                    //  only-read는 요청응답으로 엄격하게 동기화하기에 불필요
                    //      그외는 only-read가 아니라 수정이 발생하는 refresh에 해당됨
                    var memberinfo = await db.account_prime_props_GetLockAsync(asei.AccountID, tran);
                    if (null == memberinfo)
                    {
                        uac.act_code = (int)UserActionLogCode.CheckInFirst;
                        uac.act_code_name = UserActionLogCode.CheckInFirst.ToString();
                        // 유저 행이 아직 존재하지 않는 경우(memberinfo == null), SELECT... FOR UPDATE는 아무 행도 잠그지 못합니다(Gap Lock이 발생할 수 있으나 DB 엔진 / 격리 수준에 따라 다름).
                        // 만약 거의 동일한 시점에 두 요청이 들어오면 둘 다 null을 확인하고 각각 INSERT를 시도하여 Unique Constraint 위반(PK 중복) 예외가 발생할 수 있습니다. INSERT... ON DUPLICATE KEY UPDATE나 Unique 제약조건 충돌 예외를 고려한 멱등성 보장이 필요합니다.
                        //  예외는 상위로 전파해서 에러응답을 보내자!

                        // todo 최초생성이면 초기지급-데이터테이블을 토대로 초기지급을 한다.                        
                        var rt = await db.account_prime_props_AddAsync(asei.AccountID, tran);
                        if (1 > rt) throw new SessionExpireException();
                    }
                    else
                    {
                        uac.act_code = (int)UserActionLogCode.CheckIn;
                        uac.act_code_name = UserActionLogCode.CheckIn.ToString();
                    }
                    await tran.CommitAsync();

                    // 잠금은 풀고 자산들을 모조로 가져 온다.
                    //  1계정-1트랜잭션-동시성 원칙에 위배되지만, 순수 읽기성 및 dirty-read가 무관한 경우, 무엇보다도 모든 자산은 서버데이터를 신뢰해서 처리함
                    //  처리량이 많기에 잠금/트랜잭션 유지하지 않는다.
                    response.finances = await db.finances_GetListAsync(asei.AccountID, null);
                    response.inventoryitems = await db.inventoryitems_GetListAsync(asei.AccountID, null);
                }

                return Ok(response);

            }
            catch (MySqlException) // when (ex.Number == 1062) // MySQL ER_DUP_ENTRY (PK 중복 에러)
            {                
                // 클라이언트에게 재시도 안내 응답 반환, 패키지내에서 재시도하는건 아님!
                return StatusCode(StatusCodes.Status409Conflict, new
                {
                    errorCode = "RETRY_REQUIRED",
                    retryDelayMs = 300 // 0.3초 뒤 재시도 권장
                });
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}
