using Asp.Versioning;
using Common.DTO;
using log4net.Core;
using Microsoft.AspNetCore.Mvc;
using Mysqlx.Session;
using ServerCommon;
using ServerCommon.CacheMediator;
using ServerCommon.DBMediator.Contexts;
using ServerCommon.DBMediator.Models;
using ServerCommon.Exceptions;
using ServerCommon.Log;
using ServerCommon.Mvc;
using StackExchange.Redis;
using System.Text;

namespace AuthServer.Controllers.V1
{
    /// <summary>
    /// 로그인, 컨텐츠티켓 발급을 처리한다.
    ///     이 둘을 분리하고자 한다면, ALB와 서버군을 분리하라.
    ///     구현을 그대로 둔체, 앱이 분리된 ALB URL로 요청하면 된다.
    /// </summary>
    [ApiController]
    //[ApiVersion("1.0")]
    //[Route("api/v{version:apiVersion}/auth")]
    [Route("api/v1/auth")]
    public class AuthorizeController : MVCControllerBase
    {
        private readonly ILogger<AuthorizeController> reallogger;


        public AuthorizeController(ILogger<AuthorizeController> logger, IHostEnvironment env) : base(logger)
        {
            reallogger = logger;
        }

        /// <summary>
        /// get 하지 않으건 단지 파라미터를 url로 노출시키지 않기 위함
        /// </summary>
        /// <param name="request"></param>
        /// <returns></returns>
        [HttpPost]
        [Route("login")]
        public async Task<ActionResult<LogInResponse>> LogIn([FromBody] LogInRequest request)
        {
            try
            {
                LogInResponse response = new LogInResponse();
                                
                // todo 클라이언트 버전 체크
                // todo 점검 상태 체크
                

                #region 설명: maindb 분산에 대해
                //  accountid와 credential_token 다르다.
                //  credential_token(구글인증채널)로 첫 로그인, 선택된 db == 1 ,  accountid 가 없을것이다.
                //  account가 새롭게 생성된다.
                //  이 account에 페이스북인증채널을 추가하려고 시도, 이땐 LogIn 이 아니라 AttachCredential()
                //  선택된 db == 2 , accountid 는 이미 알고 있으니 insert accountcredentiallink(credential_token, accountid) 를 수행한다.
                //  즉 LogIn 과 연동추가 API가 분리되어 있어야 함.
                // 좀더 부연 설명
                // account_props_db (gamedb)와 maindb는 1대1 매칭이 되지 않음
                // 계정의 실제 데이터가 어디에 위치하는지는 계정이 소속된 maindb.account_props_shardlink 에 있음
                // 그리고 계정의 maindb sharding은 credential_token으로 정해진다. 여기서 계정은 실제 게임에서 관리될 account를 말하고 
                //  여기선 accountmember 테이블을 말한다.
                // 다른 credential_token으로 기존 계정 연동 추가를 할수도 있다. 이때 해당 credential_token이 있는 maindb와 실제 대상 accountmember가 있는 maindb가 다를 수 있다.
                //  이 경우엔 LogIn 이 아닌 AttachCredential 리퀘스트로 분리해서 처리해야함
                #endregion


                // critical db정보가 에러나면 심각한것이지! 애시당초 startup에서 에러 뱉고 종료 해야지!
                var mdb_shard_rt = ConfigHolder.DecisionMainDBShard(request.credential_token);
                var mdbinfo = ConfigHolder.GetMainDBShardInfo(mdb_shard_rt.Item1);

                long gamedbid = 0;

                using (var db = new MainDBContext(mdbinfo.primedbconnectionstring))
                using (var tran = await db.BeginTranAsync(System.Data.IsolationLevel.ReadCommitted))
                {
                    var rt = await db.Account_LogIn(request.ctype, request.credential_token, "nation", request.credential_pwd, mdb_shard_rt.Item2, tran);
                    if (null == rt) throw new Exception("AccountLogIn Physical/Logical Error");

                    // select for update(updlock) 을 걸어서 동일 계정에 대해 순차적으로 처리 되게!
                    var _r = await db.accountmember_GetLockAsync(rt.accidx);

                    useraction_common_log uac = new useraction_common_log(rt.accidx);
                    uac.reasoninfo = request.credential_token;
                    SetUACHeader(uac);
                    uacloglist.Add(uac);                  
                    

                    // Newjoin 이면 account_props_shardlink를 만들기, account_props_dblist 를 hashdivide
                    if (0 < rt.Newjoin)
                    {
                        uac.act_code = (int)UserActionLogCode.LogInNew;
                        uac.act_code_name = UserActionLogCode.LogInNew.ToString();

                        gamedbid = ConfigHolder.DecisionAccountPropDBShard(rt.accidx);
                        var propslinkrt = await db.Account_AddPropsShardDBLinkAsync(rt.accidx, gamedbid, tran);
                        if (1 > propslinkrt) throw new Exception("Please Retry, dup link");
                    }
                    else
                    {
                        uac.act_code = (int)UserActionLogCode.LogIn;
                        uac.act_code_name = UserActionLogCode.LogIn.ToString();

                        var gamedblinkinfo = await db.Account_GetShardDBLinkAsync(rt.accidx);
                        gamedbid = gamedblinkinfo.shardid;
                    }

                    // 로그인 토큰 발급
                    //  토큰에 maindbid, gamedbid 넣기
                    var asnode = await TokenManager.LoginWithKickoutAsync(rt.accidx, mdbinfo.shardid, gamedbid);
                    if (null == asnode) throw new Exception("Cache Server Error");

                    response.session_token = asnode.loginToken;
                    response.accidx = asnode.accidx;

                    // todo 특정 권한이면 여기서 contents 티켓팅도

                    await tran.CommitAsync();
                }

                return Ok(response);
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }

        }


        // 여기서 처리 되는 API 들도 account row lock을 하면?
        //  ex: 티겟팅
        //      티켓팅 티켓세션키 검증 들어가서 로직이 진행 중인 찰나에 다른 앱/연결에서 동일 계정 계정인증 거치고 티켓팅 들어와 동시에 처리되는 경우
        //      안전하게 처리는 가능하다, 하지만 티켓팅 대기열 부분이 폭주하면 maindb가 다운될 수 있다.
        //      꼭 해야한다면 이 목적의 maindb_for_ticketlock 인스턴스군을 따로 만들어라. redis로는 안되나???

        // 계정인증 , 여기선 티켓세션키가 발급, 티켓세션키에 계정번호가 포함, AuthServer와 통신하기 위한 요청자의 식별값
        //  계정인증을 통해 기존 로그인 밀어내기, 여기 티켓팅 세션도 밀어낸다. 10의 대기열을 받았는데, 다시 로그인하면 취소되고, 맨 마지막으로 대기열이 잡힘

        // 티켓팅 (응답이 대기자인 경우 동일 API를 일정시간마다 요청)
        //  로그인세션 레디스에 있는지 검사
        //  없다면 현재 대기열 등록해야 하는지 검사
        //  대기열에 등록해야 한다면 이미 대기열에 있는지 검사
        //  정상적으로 티켓팅(로그인세션키)이 가능하면 티켓팅하고 로그인세션 레디스에 추가하고~
        //      중복 방지
        //          

        // 주기적으로 대기열에서 서비스 가능으로 변경 하는건 누가 해야할까?[

        /// <summary>
        /// 컨텐츠티켓 요청
        /// </summary>
        /// <param name="logintoken">로그인토큰</param>
        /// <param name="prevwaitnumber">이전에 받았던 대기열 번호, 재계산 대기번호가 이 번호 넘어가면, 이 값으로 리턴 시켜 준다.</param>
        /// <returns></returns>
        [HttpPost]
        [Route("contentsticket/{logintoken}/{prevwaitnumber:long}")]
        public async Task<ActionResult<ContentsTicketResponse>> GetContentsTicket(string logintoken, long prevwaitnumber)
        {
            try
            {
                ContentsTicketResponse response = null;

                // Token-Redis 를 접근하면 안된다.
                //// logintoken 검증
                //var node = await TokenManager.ValidLogInTokenAsync(logintoken);
                //if (node == null) throw new Exception("Need LogIn");
                long accidx = TokenManager.ExtractAccidx(logintoken);
                // 발급 신청을 한다.
                response = await TokenManager.IssueContentsTicket(logintoken, accidx, prevwaitnumber);

                // todo 개선고려점 - 0.2초 내에 곧바로 발급이 가능하다고 판단되면, 서버에서 delay 하고 재요청 1번만 더 해본다.
                if(response.bwaiting && !response.bshowwaitnumber)
                {
                    await Task.Delay(200, HttpContext.RequestAborted);
                    response = await TokenManager.IssueContentsTicket(logintoken, accidx, prevwaitnumber);
                }

                return Ok(response);

            }
            catch (SessionExpireException ex)
            {
                // 세션 만료는 클라이언트가 로그인 창으로 유도할 수 있도록 401 반환
                return Unauthorized(new { Message = "Session Expired, Need LogIn" });
            }
            catch (OperationCanceledException)
            {
                // 유저가 0.2초 대기 중 창을 닫은 경우 정상 취소 처리
                return StatusCode(StatusCodes.Status499ClientClosedRequest); // Client Closed Request
            }
            catch (Exception ex)
            {
                return BadRequest(new { ex.Message });
            }
        }

    }
}
