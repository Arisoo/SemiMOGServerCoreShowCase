using log4net;
using log4net.Appender;
using log4net.Repository.Hierarchy;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon.Log
{
    public static class LogConfigUtil
    {
        /// <summary>
        /// Root 로거에 등록된 ConsoleAppender를 런타임에 제거하고 자원을 해제합니다.
        /// </summary>
        /// <param name="appenderName">제거할 어펜더 이름 (기본값: "ConsoleAppender")</param>
        public static void RemoveConsoleAppender(string appenderName = "ConsoleAppender")
        {
            var assembly = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();

            // log4net Repository를 Hierarchy로 캐스팅
            if (LogManager.GetRepository(assembly) is not Hierarchy hierarchy)
            {
                return;
            }

            // 1. 이름으로 정확히 타겟팅해서 제거하는 경우
            var targetAppender = hierarchy.Root.RemoveAppender(appenderName);
            if (targetAppender != null)
            {
                targetAppender.Close(); // 자원 정리
                return;
            }

            // 2. (옵션) 만약 이름이 달라도 콘솔 관련 Appender라면 모두 제거하고 싶을 때
            foreach (var appender in hierarchy.Root.Appenders.ToArray())
            {
                if (appender is ConsoleAppender or ManagedColoredConsoleAppender)
                {
                    hierarchy.Root.RemoveAppender(appender);
                    appender.Close();
                }
            }
        }
    }
}
