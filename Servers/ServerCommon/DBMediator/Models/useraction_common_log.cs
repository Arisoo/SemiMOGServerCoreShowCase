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
    /// </summary>
    public partial class useraction_common_log
    {
        public long ridx { get; set; }
        public string act_guid { get; set; }
        public DateTime act_dt { get; set; }
        public int act_code { get; set; }
        public long act_owner { get; set; }
        public string act_code_name { get; set; } = string.Empty;

        public string reasoninfo { get; set; } = string.Empty;

        public string result_type { get; set; } = string.Empty;
        public string result_idx { get; set; } = string.Empty;

        public long result_pre_count { get; set; }

        public long result_post_count { get; set; }
        public long result_chg_count { get; set; }

        public string postinfo { get; set; } = string.Empty;

        /// <summary>
        /// 계정레벨 같은거
        /// </summary>
        public long level { get; set; } = 1;

        /// <summary>
        /// 접속한 클라이언ㅌ IP
        /// </summary>
        public string iploc { get; set; } = string.Empty;
        public int result_lv { get; set; } = 1;

        public useraction_common_log()
        {
            act_guid = Guid.NewGuid().ToString();
            act_code_name = "";
            reasoninfo = "";

            result_type = "";
            result_idx = "";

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

                level = header.level;
                iploc = header.iploc;
            }
            else
            {
                act_guid = Guid.NewGuid().ToString();
                act_code_name = "";
                reasoninfo = "";

                level = 0;
                iploc = "";
            }

            result_type = "";
            result_idx = "";

        }
    }
}
