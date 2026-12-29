using Microsoft.AspNetCore.Mvc;
using ServerCommon;
using ServerCommon.DBMediator.Models;
using ServerCommon.Mvc;

namespace StatlessServiceServer.Controllers
{
    // 
    public class _ControllerBase : MVCControllerBase
    {
        
        public _ControllerBase(Microsoft.Extensions.Logging.ILogger l) : base(l) { }

        // 결론: AccountSeesionNode에 저장하기
        // 1. 계정번호로 MainDBShard 얻어오기, 해당 MainDBShard 안에서 계정번호로 AccountProp(Game)DBShard 얻어오기
        //  성능개선 방안 - maindbshard, gamedbshard 번호를 AccountSessionNode에 저장해 둔다
        //      shard 갯수 조절로 인한 재배치시엔 당연히 redis 초기화해야지(redis를 파일에 기록해 둿다 복원하는 기능을 쓰면 안된다. 그럼에도)
        //      문제는 account_props_shardlink 가 얻어지지 않은 시점이 존재한다.
        //      하지만 dbshard 정보들을 사용하는 문맥은 contents ticket 발급 이후이,
        //      contents ticket 발급시 dbshard 정보들을 체워 넣는다. 티켓발급 트래픽은 최대치가 정해져 있음
        //      하지만 로그인부터 진입제어가 된다. 로그인토큰,컨텐츠티켓 상태객체를 두어 동기화를 하기에
        //      따라서 AccountSessionNode에 dbinfo를 셋팅하는건 "로그인"에서 하면된다.
        //          로그인에서 테이블행 잠금으로 로그인 자체가 진입제어된다.
        //          토큰/티켓등으로 동기화가 제어된다.
        //          아무리 해킹해서 곧바로 요청을 보내도, 유효하지 않으면 처리를 안하면 된다.
        //          탈취할려는 로그인토큰,컨텐츠티켓,계정번호 알아냈다면 모를까. 이것 자체가 불가능에 가깝게 구현하면 된다.            
                
    }
}
