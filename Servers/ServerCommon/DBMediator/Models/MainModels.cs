using Amazon.S3.Model;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon.DBMediator.Models
{
    // 공통
    //  ridx는 정수 1씩 증가하는 행번호, primary clustered index 로 사용
    //      명확한 이름이 필요할땐 관련된 이름으로 사용할것

    /// <summary>
    /// 인증정보, 
    /// </summary>
    public partial class accountcredentiallink
    {
        public long ridx { get; set; }

        /// <summary>
        /// 연결된 accountprimeinfo
        /// </summary>
        public long accountidx { get; set; }

        /// <summary>
        /// 계정식별자(아이디방식, 타채널에서 얻어온 고유 토큰)
        ///     암호화 해서 관리 하도록
        /// </summary>
        public string token { get; set; }

        /// <summary>
        /// 추후 재배치가 필요할때 token sum 미리한 값으로 빠르게 하기 위함
        /// </summary>
        public long tokensum { get; set; }

        /// <summary>
        /// 암호화 해서 관리 하도록
        /// MD5는 암호화 된게 아니다!!
        /// </summary>
        public string pwd { get; set; }

        public string ctype { get; set; }
        public DateTime create_dt { get; set; }
        public DateTime recent_dt { get; set; }

    }

    public partial class accountmember
    {
        /// <summary>
        /// ridx에 해당되지만, 명확하게 계정번호
        ///     해당 테이블이 소속된 maindb 마다 시작값이 다르다.
        ///     autoincrement 셋팅시 초기값을 소속된 maindb 번호에 맞게 셋팅
        /// </summary>
        public long accidx { get; set; }

        public DateTime create_dt { get; set; }
        public DateTime recent_dt { get; set; }

        public DateTime last_login_dt { get; set; }
    }

    public partial class loginresult : accountmember
    {
        public int Newjoin {  get; set; }
        public DateTime cur_dt { get; set; }

    }

    /// <summary>
    /// 계정의 실제 세부적인 테이블들은 분산/분할해서 관리하는데, 그 위치
    /// </summary>
    public partial class account_props_shardlink
    {
        public long ridx { get; set; }
        public long accidx { get; set; }
        public long shardid { get; set; }
    }

}
