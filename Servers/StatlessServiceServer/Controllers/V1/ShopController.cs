using Asp.Versioning;
using Common.DTO;
using Common.StorageModels.AccountProp;
using Microsoft.AspNetCore.Mvc;
using MySql.Data.MySqlClient;
using ServerCommon;
using ServerCommon.DBMediator.Contexts.GameDB;
using ServerCommon.DBMediator.Models;
using ServerCommon.Exceptions;
using System.Collections;
using System.Collections.Generic;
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
            // 2차 개선 계획
            //  1-AssetContainer
            //  2-AssetSpender (1-AssetContainer에서 꺼내고 없으면 db에서 읽어들이고 처리결과를 1에 넣는다.)
            //  3-AssetTaker (2번 과 마찬가지로 처리대상을 항상 1번에 유지시킨다.)
            //  1번에 기록된 need_dbquery 항목들을 일괄 처리 한다.
            //  2,3 맥락에서 갱신이 필요한 항목
            //      추가,삭제
            //      복잡한 시퀀스 -> 추가 >> 갱신 >> 삭제
            //          한 요청에서 이렇게 복잡한 시퀀스가 일어나지 않게 비지니스 설계가 필요하겠죠?
            //      보통 한액션당 1요청이 기본이다.
            //          1초에 10번 처럼 스패밍한것은 모아서 보내고, 결국은 갱신등의 동일한 유형이 반복되는것
            //          유저가 손가락 아프게 그것이 맛이라고...이렇게 설계하는게 과연 올바른가? 몇개 소비하시겠습니까가 맞지 아니한가?
            //          게임이니까? si실물이면 연타를..."이체를 연타하시겠습니까??" 실물소프트웨어라면 오히려 더 유저편의성을!
            try
            {
                BuyFinanceByJewelResponse response = new();
                var asei = GetAccountSessionEssentialInfo();
                var gamedbinfo = ConfigHolder.GetAccountPropDBInfo(asei.gamedbid);

                // 트랜잭션을 기본 규칙으로 한다.              
                using (var db = new GameDBContext(gamedbinfo.primedbconnectionstring))
                using (var tran = await db.BeginTranAsync(System.Data.IsolationLevel.ReadCommitted))
                {
                    var uac = CreateLeaderUAC(asei.AccountID, ServerCommon.Log.UserActionLogCode.Shop_BuyGoldWithJewel);

                    // rule - 티켓팅 통과후 모든 실제 요청은 항상 account_prime_props_GetLockAsync 을 통해 1계정-1트랜잭션-동시성 원칙을 준수할 것!
                    //  only-read or dirty-read 경우는 제외
                    //  only-read는 요청응답으로 엄격하게 동기화하기에 불필요
                    //      그외는 only-read가 아니라 수정이 발생하는 refresh에 해당됨
                    var memberinfo = await db.account_prime_props_GetLockAsync(asei.AccountID, tran);

                    // 이것은 샘플입니다~
                    //  자세한건 데이터테이블에서 상품코드로 처리 해야겠지요?
                    long prdno = 123;
                    uac.reasoninfo = $"productno-{prdno}";
                    long jewel_need = 10;
                    long gold_add = 10000 * jewel_need;

                    AssetSpendHelper assetSpendHelper = new AssetSpendHelper
                    {
                        accidx = asei.AccountID,
                        uacloglist = uacloglist,
                        gdb = db,
                        tran = tran,
                        uac_leader = uac
                    };

                    await assetSpendHelper.SpendFinanceAsync(AssetType.FT_Jewel, jewel_need);

                    // response.updateinfo 보너스즉 동기화는 헬퍼클래스가 셋팅해 준다.
                    AssetTakingHelper assetTakingHelper = new AssetTakingHelper
                    {
                        accidx = asei.AccountID,
                        uacloglist = uacloglist,
                        db = db,
                        tran = tran,
                        finDict = assetSpendHelper.finlist.ToDictionary(r => r.fidx),
                        uac_leader = uac,
                        updatePack = response.updateinfo
                    };
                    await assetTakingHelper.GoldIncAsync(gold_add);

                    // 최종 커밋
                    await tran.CommitAsync();

                    // 소모 에셋 동기화, 요청에 맞는것만 맵핑 시켜라
                    response.sync_finance = assetSpendHelper.finlist.FirstOrDefault(row => row.fidx == (int)AssetType.FT_Jewel);
                    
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
