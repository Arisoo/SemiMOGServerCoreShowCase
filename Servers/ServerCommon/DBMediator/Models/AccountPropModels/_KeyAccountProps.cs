using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon.DBMediator.Models.AccountPropModels
{
    public partial class account_prime_props
    {
        public long ridx {  get; set; }
        public long accidx { get; set; }
        public DateTime recent_dt { get; set; }
    }

    public partial class finances
    {
        public long ridx { get; set; }
        public long accidx { get; set; }
        public int fidx { get; set; }
        public long free_quantities { get; set; }
        public long paid_quantities { get; set; }

    }



}
