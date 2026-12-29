using MySqlX.XDevAPI;
using ServerCommon.Log;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon.DBMediator.Models
{
    /// <summary>
    /// 로그테이블 파티셔닝 및 관리 on mysql
    ///     1 기본키를 ridx+act_dt 로 걸것
    ///     2 매일 지정된 시각 파티션을 매일 7일치 충분히 만들기
    ///     3 매일 지정된 시각에 전날 행들을 일단위 파티셔닝
    ///     4 오래된 파티션들을 순수 파일로 백업하고 지우기
    ///         백업된파일로 부터 오래된 로그를 조회하는 기능은 따로 만들어 둬야 함
    ///         
    /// innodb_autoinc_lock_mode = 2 (Interleaved):
    ///     서버 여러 대에서 로그 테이블로 동시 다발적인 INSERT가 들어올 때 테이블 락 경합을 방지하기 위해 
    ///     MySQL 설정(my.cnf)에서 이 값이 2로 되어 있는지 확인해 두시면 좋습니다. (MySQL 8.0은 기본값이 2입니다.)
    /// 기획/운영 요구로 TEXT 및 긴 문자열을 유지할 때의 필수 체크: ROW_FORMAT=DYNAMIC
    ///     해당 필드의 실제 값이 분리된 공간에 저장하기 위함
    /// 해당 테이블의 인덱스
    ///     검색용 인덱스는 백업db에만 생성하도록
    /// 동일한 스키마의 login_log 테이블을 만들어, 빠른 retention 체크용을 만들어 둬도 좋음.
    ///     login과 checkin 2개를 해당 테이블에 기록하게 둬서, 시도와 성공도 마련해 두면 좋다.
    /// </summary>
    public partial class useraction_common_log
    {
        public long ridx { get; set; }
        public string act_guid { get; set; }
        public DateTime act_dt { get; set; }
        public int act_code { get; set; }
        public long act_owner { get; set; }
        public string act_code_name { get; set; }

        public string reasoninfo { get; set; }

        public string result_type { get; set; }
        public string result_idx { get; set; }

        /// <summary>
        /// 경우에 따라 레벨이 될수도
        /// </summary>
        public string result_pre_count { get; set; }
        /// <summary>
        /// 경우에 따라 레벨이 될수도
        /// </summary>
        public string result_post_count { get; set; }
        public string result_chg_count { get; set; }

        /// <summary>
        /// kor로 표준이름
        /// </summary>
        public string result_name { get; set; }

        /// <summary>
        /// 계정레벨 같은거
        /// </summary>
        public long level { get; set; }

        /// <summary>
        /// 접속한 클라이언ㅌ IP
        /// </summary>
        public string iploc { get; set; }

        /// <summary>
        /// no table
        /// </summary>
        public string codenamekor { get; set; }

        public useraction_common_log()
        {
            act_guid = Guid.NewGuid().ToString();
            act_code_name = "";
            reasoninfo = "";

            result_type = "";
            result_idx = "";

            result_pre_count = "0";
            result_post_count = "0";
            result_chg_count = "0";

            result_name = "";
            iploc = "";
        }

        public useraction_common_log(long accidx)
        {
            act_owner = accidx;
            act_dt = DateTime.UtcNow;
            act_guid = Guid.NewGuid().ToString();
            act_code_name = "";
            reasoninfo = "";

            result_type = "";
            result_idx = "";

            result_pre_count = "0";
            result_post_count = "0";
            result_chg_count = "0";

            result_name = "";
            iploc = "";
        }

        public useraction_common_log(long accidx, UserActionLogCode code)
        {
            act_owner = accidx;
            act_dt = DateTime.UtcNow;
            act_guid = Guid.NewGuid().ToString();
            act_code = (int)code;
            act_code_name = code.ToString();
            reasoninfo = "";

            result_type = "";
            result_idx = "";

            result_pre_count = "0";
            result_post_count = "0";
            result_chg_count = "0";

            result_name = "";
            iploc = "";
        }

        public useraction_common_log(useraction_common_log header)
        {
            if (null != header)
            {
                act_owner = header.act_owner;
                act_dt = header.act_dt;
                act_guid = header.act_guid;
                act_code = header.act_code;
                act_code_name = header.act_code_name;
                reasoninfo = header.reasoninfo;

                result_name = header.result_name;
                level = header.level;
                iploc = header.iploc;
            }
            else
            {
                act_guid = Guid.NewGuid().ToString();
                act_code_name = "";
                reasoninfo = "";

                result_name = "";
                level = 0;
                iploc = "";
            }

            result_type = "";
            result_idx = "";

            result_pre_count = "0";
            result_post_count = "0";
            result_chg_count = "0";
        }
    }
}
