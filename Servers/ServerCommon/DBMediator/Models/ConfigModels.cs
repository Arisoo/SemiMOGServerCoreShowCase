using Amazon.S3.Model;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon.DBMediator.Models
{
    // 여기는 RDBMS.ConfigDB 의 테이블을 맵핑할 클래스
    //  클래스명이 곧 테이블명, 호환성을 위해 소문자로
    //  클래스의 필드명이 테이블내 필드명,
    //      과급적 소문자로, 필드이름이 set/get 으로 시작하지 말것!


    public interface IRedisDBInfoReadOnly
    {
        long shardid { get; }
        string name { get; }
        string connectionstring {  get; }
    }

    public partial class logintokenredis_dblist : IRedisDBInfoReadOnly
    {
        public long shardid { get; }
        public string name { get; set; }
        public string connectionstring { get; set;  }
    }

    public partial class issuewaitingredis_dblist : IRedisDBInfoReadOnly
    {
        public long shardid { get; }
        public string name { get; set; }
        public string connectionstring { get; set; }
    }

    // 서버전용 암호화키
    //     해당 암호화키는 어디에 보관하고 로딩할지는 실제 프로젝트의 보안 정책을 따를것

    /// <summary>
    /// maindb (주로 계정 기본 정보등 글로벌하게 관리되는)도 샤딩해서 관리한다.
    ///     10억 미만은 single database(데이터베이스 이름 기준, 이를 논리데이터베이스라고함, 논리데이터베이스가 db instance에 배치되는 형태)로도 가능함
    ///         RAM, Replica 등으로 커버가 가능
    /// [maindb 샤딩] request.credential_token 을 hashdivide 해서 대상 MainDB 를 얻어냄
    ///  이 정보는 account_props_shardlink 처럼 저장되지 않고, 계산식으로 항상 얻어내야 한다.
    ///  따라서 MainDB 샤드수는 논리적으로 충분히 마련해 두고, 물리적(인스턴스) 분산은 상황에 맞게!
    ///  클라는 credential_token으로 먼저 인증한다. credential_token이 실제 maindb 몇번에 있는지 링크 정보는 없다.
    ///     인증정보,계정정보 레코드 수가 과하게 많아서 maindb 물리적 분산/샤딩을 하는데, 
    ///     데이터베이스(데이터베이스 이름 단위)를 유동적으로 늘렸다 줄였다하면 결국 credentialshardlink 를 중앙관리해야하는데
    ///         그러면 여기 singlepoint 가 또 병목이 생기고, RAM 자체가 커버가 불가능할 수 있다.
    ///     따라서 엄격하고 변하지 않는 hashdivide 연산을 통해서 물리 위치를 얻어내야 한다.
    ///     충분히 준비 했는데, 데이터베이스 추가가 필요한 경우엔, 점검을 걸고 기존의 모든 레코드들을 재배치 시켜야 하는데, 
    ///         이 경우 계정번호에 문제가 생긴다. 이것을 해결하려면 계정고유키를 정수가 아닌 GUID 를 써야 한다.
    /// </summary>
    public interface IMainDBInfoReadOnly
    {
        long shardid {  get; }
        string name { get; }

        /// <summary>
        /// maindb가 여러개 일 경우 계정번호가 글로벌 해야하기에 시작값이다.
        ///     accountmember 에서 소속된 db 마다 auto_increament 시작값을 다르게 해줘야 함
        /// </summary>
        long accidx_start { get; }

        /// <summary>
        /// 로그인 프로시저에서
        ///     생성전에 이 값보다 크거나 같으면 생성 못한다고 에러 밷기
        ///     생성후에 이 값보다 크면 생성 못한다고 에러 밷기
        /// </summary>
        long accidx_end { get; }

        /// <summary>
        /// 반드시 암호화 해서 관리!
        /// 기본 db 연결 스트링
        /// </summary>
        string primedbconnectionstring { get; }

        /// <summary>
        /// 반드시 암호화 해서 관리!
        /// 로그 db 연결 스트링
        /// </summary>
        string logdbconnectionstring { get; }
    }
    public partial class main_dblist : IMainDBInfoReadOnly
    {
        public long shardid { get; set; }
        public string name { get; set; }

        /// <summary>
        /// maindb가 여러개 일 경우 계정번호가 글로벌 해야하기에 시작값이다.
        ///     accountmember 에서 소속된 db 마다 auto_increament 시작값을 다르게 해줘야 함
        /// </summary>
        public long accidx_start { get; set; }

        /// <summary>
        /// 로그인 프로시저에서
        ///     생성전에 이 값보다 크거나 같으면 생성 못한다고 에러 밷기
        ///     생성후에 이 값보다 크면 생성 못한다고 에러 밷기
        /// </summary>
        public long accidx_end { get; set; }

        /// <summary>
        /// 반드시 암호화 해서 관리!
        /// 기본 db 연결 스트링
        /// </summary>
        public string primedbconnectionstring { get; set; }

        /// <summary>
        /// 반드시 암호화 해서 관리!
        /// 로그 db 연결 스트링
        /// </summary>
        public string logdbconnectionstring { get; set; }
    }

    /// <summary>
    /// 실제 계정/유저의 세부 데이터 db 샤드 리스트
    /// </summary>
    public interface IAccountPropDBInfoReadOnly
    {
        long shardid { get;  }
        string name { get;  }

        /// <summary>
        /// 반드시 암호화 해서 관리!
        /// 기본 db 연결 스트링
        /// </summary>
        string primedbconnectionstring { get;  }

        /// <summary>
        /// 반드시 암호화 해서 관리!
        /// 로그 db 연결 스트링
        /// </summary>
        string logdbconnectionstring { get;  }
    }
    public partial class account_props_dblist : IAccountPropDBInfoReadOnly
    {
        public long shardid { get; set; }
        public string name { get; set; }

        /// <summary>
        /// 반드시 암호화 해서 관리!
        ///     서버들 에서만 쓸 공통 암호화키를 사용
        ///     해당 암호화키는 어디에 보관하고 로딩할지는 실제 프로젝트의 보안 정책을 따를것
        /// 기본 db 연결 스트링
        /// </summary>
        public string primedbconnectionstring { get; set; }

        /// <summary>
        /// 반드시 암호화 해서 관리!
        /// 로그 db 연결 스트링
        /// </summary>
        public string logdbconnectionstring { get; set; }
    }

}
