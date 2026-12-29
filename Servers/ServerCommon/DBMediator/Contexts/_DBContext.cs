using Dapper;
using MySql.Data.MySqlClient;

namespace ServerCommon.DBMediator.Contexts
{
    public class DBContext : IDisposable
    {
        protected MySqlConnection _connection;
        public MySqlConnection Connection => _connection;
        public DBContext(string connectStr)
        {
            _connection = new MySqlConnection(connectStr);
            _connection.Open();
        }

        private bool disposed;
        ~DBContext()
        {
            this.Dispose(false);
        }

        public void Dispose()
        {
            this.Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (this.disposed) return;

            if (disposing)
            {
                // IDisposable 인터페이스를 구현하는 멤버들을 여기서 정리합니다.
                if (null != _connection)
                {
                    try
                    {
                        _connection.Close();
                    }
                    catch (Exception e)
                    {
                        Console.WriteLine(e.Message);
                    }
                    _connection.Dispose();
                }
            }

            // .NET Framework에 의하여 관리되지 않는 외부 리소스들을 여기서 정리합니다.
            this.disposed = true;
        }


        public MySqlTransaction BeginTran(System.Data.IsolationLevel _IsolationLevel = System.Data.IsolationLevel.ReadCommitted)
        {
            return _connection.BeginTransaction(_IsolationLevel);
        }

        public async Task<MySqlTransaction> BeginTranAsync(System.Data.IsolationLevel _IsolationLevel = System.Data.IsolationLevel.ReadCommitted)
        {
            return await _connection.BeginTransactionAsync(_IsolationLevel);
        }

        //서버 시각
        public DateTime Now { get { return _connection.Query<DateTime>("SELECT NOW();").First(); } }
        public DateTime Today { get { return Now.Date; } }

        public List<string> ShowDatabases()
        {
            return _connection.Query<string>("SHOW DATABASES;").ToList();
        }
    }
}
