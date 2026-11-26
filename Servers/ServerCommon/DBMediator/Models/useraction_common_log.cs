using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon.DBMediator.Models
{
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
