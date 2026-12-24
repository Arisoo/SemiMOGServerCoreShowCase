using Common.DTO;
using RoomServer.GameRooms;
using ServerCommon;
using ServerCommon.DBMediator.Contexts.GameDB;

namespace RoomServer.DBMediators
{
    

    public partial class LoadPlayerInfo : DBQueryRequest
    {
        public PlayerInGameRoom player;
        public override async Task ProcessAsync()
        {
            Console.WriteLine("LoadPlayerInfo start");
            try
            {
                long gamedbid = player.clientSession.accountSessionNode.gamedbid;                
                var gamedbinfo = ConfigHolder.GetAccountPropDBInfo(gamedbid);
                using (var db = new GameDBContext(gamedbinfo.primedbconnectionstring))
                using (var tran = await db.BeginTranAsync(System.Data.IsolationLevel.ReadCommitted))
                {
                    // rule - 티켓팅 통과후 모든 실제 요청은 항상 account_prime_props_GetLockAsync 을 통해 1계정-1트랜잭션-동시성 원칙을 준수할 것!
                    //  only-read or dirty-read 경우는 제외
                    //  only-read는 요청응답으로 엄격하게 동기화하기에 불필요
                    //      그외는 only-read가 아니라 수정이 발생하는 refresh에 해당됨
                    var memberinfo = await db.account_prime_props_GetLockAsync(player.accidx, tran);

                    // todo load ...

                    await tran.CommitAsync();
                }

                // push complete to player.gameRoom                
                LoadPlayerInfoComplete msg = new LoadPlayerInfoComplete(player, ErrorCode.Success);
                player.gameRoom.PushClassicMessage(msg, true);
            }
            catch
            {
                // push complete with error to player.gameRoom
                LoadPlayerInfoComplete msg = new LoadPlayerInfoComplete(player, ErrorCode.ExpiredSession);
                player.gameRoom.PushClassicMessage(msg, true);
            }
        }
    }
}
