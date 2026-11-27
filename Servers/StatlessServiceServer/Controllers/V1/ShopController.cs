using Asp.Versioning;
using Common.DTO;
using Common.StorageModels.AccountProp;
using Microsoft.AspNetCore.Mvc;
using MySql.Data.MySqlClient;
using ServerCommon;
using ServerCommon.DBMediator.Contexts.GameDB;
using ServerCommon.Exceptions;
using ZstdSharp.Unsafe;

namespace StatlessServiceServer.Controllers.V1
{

    [ApiController]
    //[ApiVersion("1.0")]
    //[Route("api/v{version:apiVersion}/shop")]
    [Route("api/v1/shop")]
    public partial class ShopController : _ControllerBase
    {
        private readonly ILogger<ShopController> reallogger;

        public ShopController(ILogger<ShopController> logger, IHostEnvironment env) : base(logger)
        {
            reallogger = logger;
        }

        [HttpPost]
        [Route("gold/buy")]
        public async Task<ActionResult<CheckInResponse>> BuyGoldWithJewel([FromBody] BuyFinanceByJewelRequest request)
        {
            try
            {
                BuyFinanceByJewelResponse response = new();
                var asei = GetAccountSessionEssentialInfo();
                var gamedbinfo = ConfigHolder.GetAccountPropDBInfo(asei.gamedbid);

                // 트랜잭션을 기본 규칙으로 한다.              
                using (var db = new GameDBContext(gamedbinfo.primedbconnectionstring))
                using (var tran = await db.BeginTranAsync(System.Data.IsolationLevel.ReadCommitted))
                {
                    // rule - 티켓팅 통과후 모든 실제 요청은 항상 account_prime_props_GetLockAsync 을 통해 1계정-1트랜잭션-동시성 원칙을 준수할 것!
                    //  only-read or dirty-read 경우는 제외
                    //  only-read는 요청응답으로 엄격하게 동기화하기에 불필요
                    //      그외는 only-read가 아니라 수정이 발생하는 refresh에 해당됨
                    var memberinfo = await db.account_prime_props_GetLockAsync(asei.AccountID, tran);

                    // 이것은 샘플입니다~
                    //  자세한건 데이터테이블에서 상품코드로 처리 해야겠지요?
                    long jewel_need = 10;
                    long gold_add = 10000 * jewel_need;

                    var finlist = await db.finances_GetListAsync(asei.AccountID, tran);
                    await AssetSpendHelper.SpendFinanceAsync(AssetType.FT_Jewel, jewel_need, db, tran, finlist);

                    // todo overflow??
                    var gold = finlist.FirstOrDefault(row => row.fidx == (int)AssetType.FT_Gold);
                    if (null == gold)
                    {
                        // 이 경우 ridx를 알수 없지만, 실제로 ridx를 쓰지 않으니 무관
                        gold = new finances { accidx = asei.AccountID, fidx = (int)AssetType.FT_Gold, free_quantities = gold_add, paid_quantities = 0 };
                        await db.finances_AddAsync(gold, tran);
                    }
                    else
                    {
                        gold.free_quantities += gold_add;
                        await db.finances_UpdateAsync(gold, tran);
                    }

                    // todo 소모되고 증가된 로깅 add logitem to logholder - 추후 Middleware post-processing 단계에서 응답 다 준뒤 dbms 로그 테이블에 추가한다.
                    await tran.CommitAsync();

                    response.sync_finance = finlist.FirstOrDefault(row => row.fidx == (int)AssetType.FT_Jewel);
                    response.updateinfo.finances.Add(gold);
                }

                return Ok(response);

            }
            catch(CommonErrorCodeReturnExceptioin ex)
            {
                return Ok(new ResponseBase { ec_message = ex.erCode.ToString(), errorcode = (int)ex.erCode });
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
