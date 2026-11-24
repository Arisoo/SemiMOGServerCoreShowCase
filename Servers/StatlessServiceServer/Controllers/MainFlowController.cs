using Common.DTO;
using Microsoft.AspNetCore.Mvc;
using MySql.Data.MySqlClient;
using Mysqlx.Crud;
using ServerCommon;
using ServerCommon.CacheMediator;
using ServerCommon.DBMediator.Contexts;
using ServerCommon.Mvc;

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
                        // 유저 행이 아직 존재하지 않는 경우(memberinfo == null), SELECT... FOR UPDATE는 아무 행도 잠그지 못합니다(Gap Lock이 발생할 수 있으나 DB 엔진 / 격리 수준에 따라 다름).
                        // 만약 거의 동일한 시점에 두 요청이 들어오면 둘 다 null을 확인하고 각각 INSERT를 시도하여 Unique Constraint 위반(PK 중복) 예외가 발생할 수 있습니다. INSERT... ON DUPLICATE KEY UPDATE나 Unique 제약조건 충돌 예외를 고려한 멱등성 보장이 필요합니다.
                        //  예외는 상위로 전파해서 에러응답을 보내자!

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
            catch (MySqlException ex) // when (ex.Number == 1062) // MySQL ER_DUP_ENTRY (PK 중복 에러)
            {
                // 트랜잭션은 catch 블록을 빠져나가며 자동 롤백됨
                //_logger.LogInformation("동시 생성 감지됨 (AccountID: {AccountID}). 재시도 흐름으로 전환합니다.", asei.AccountID);

                // 이미 먼저 들어간 요청에 의해 생성이 끝났으므로, 
                // 트랜잭션 밖에서 이미 생성된 데이터를 다시 읽어 정상 응답(200 OK)을 내려줌
                CheckInResponse response = new();
                response.errorcode = (int)ErrorCode.NeedRetry;
                response.ec_message = ErrorCode.NeedRetry.ToString();
                return Ok(response);
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }
    }
}
