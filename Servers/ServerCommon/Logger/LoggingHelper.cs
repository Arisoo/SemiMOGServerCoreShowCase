using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ServerCommon.DBMediator.Contexts;
using ServerCommon.DBMediator.Contexts.LogDB;
using ServerCommon.DBMediator.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ServerCommon.Log
{
    public static class LoggingHelper
    {
        public static Task PostFuncAsync(HttpContext context, ILogger CommonLogger)
        {

            if (!context.Items.TryGetValue(HTTPContextKey.UAC_LogList, out var rawList) ||
                rawList is not List<useraction_common_log> uacloglist ||
                uacloglist.Count == 0)
            {
                return Task.CompletedTask;
            }
            
            return processLoggingAsync(uacloglist, CommonLogger);
        }

        public static Task PostFuncAsync(List<useraction_common_log> uacloglist, ILogger CommonLogger)
        {
            return processLoggingAsync(uacloglist, CommonLogger);
        }

        private static async Task processLoggingAsync(List<useraction_common_log> uacloglist, ILogger CommonLogger)
        {
            try
            {                
                // 1. 1개의 계정에 대해서만 처리되니, 첫노드에서 db 연결 정보를 얻어온다.
                //  여기선 db에서 직접 링크정보를 읽어와야한다. redis에서 읽어 오면 안된다.
                long accidx = uacloglist[0].act_owner;
                var maindbinfo = ConfigHolder.GetMainDBShardInfoByAccId(accidx);
                if (null == maindbinfo)
                {
                    // critical - 발생해서는 안되는 - 계정번호 자체가 잘못됬거나, maindb 별 계정번호 범주가 잘못되었거나, 설정 잘못임
                    CommonLogger.LogError($"logging critical {accidx} nosuch maindbinfo");
                    return;
                }

                using (var maindb = new MainDBContext(maindbinfo.primedbconnectionstring))
                {
                    var gamelinkinfo = await maindb.Account_GetShardDBLinkAsync(accidx, null);
                    if (null == gamelinkinfo)
                    {
                        // critical - 발생해서는 안되는 - 강제로 계정 샤드링크를 수정했거나, 리샤딩으로 재배치 안한 경우
                        CommonLogger.LogError($"logging critical {accidx} nosuch gamelinkinfo");
                        return;
                    }

                    var gamedbinfo = ConfigHolder.GetAccountPropDBInfo(gamelinkinfo.shardid);
                    if (null == gamedbinfo)
                    {
                        // critical - 발생해서는 안되는 - 강제로 계정 샤드링크를 수정했거나, 리샤딩으로 재배치 안한 경우
                        CommonLogger.LogError($"logging critical {accidx} nosuch gamedbinfo");
                        return;
                    }

                    int processedCount = 0; // 성공한 로그 인덱스 추적
                    try
                    {
                        using (var logdb = new LogDBContext(gamedbinfo.logdbconnectionstring))
                        {
                            // null 필드 사전 보정 (순회 전 1회 보정)
                            foreach (var log in uacloglist)
                            {
                                log.reasoninfo ??= "";
                                log.result_type ??= "";
                                log.result_idx ??= "";
                                log.result_pre_count ??= "";
                                log.result_post_count ??= "";
                                log.result_chg_count ??= "";
                                log.result_name ??= "";
                                log.iploc ??= "";
                            }

                            // Reverse 없이 정방향 순회 (시간순 유지)
                            for (int i = 0; i < uacloglist.Count; i++)
                            {
                                var current = uacloglist[i];

                                await logdb.CommonLogAddAsync(current);
                                processedCount++; // 성공 시에만 카운트 증가

                            }
                        }
                    }
                    catch (Exception dbEx)
                    {
                        // 1건 처리중 실패하면 연쇄 실패 가능성이 높으니, 곧바로 쿼리 중단하고 남은 로그 파일덤핑
                        var remainingLogs = uacloglist.Skip(processedCount).ToList();
                        CommonLogger.LogError(dbEx, $"[LogDB] DB 적재 실패. 파일로 덤프합니다. 잔여 로그: {remainingLogs.Count}건");

                        // DB 실패로 남아있는 모든 로그를 일괄 파일 덤프
                        await WriteFallbackLogsToFileAsync(remainingLogs, CommonLogger);
                    }
                }
            }
            catch (Exception e)
            {
                // 여긴 crush 방지, 로깅시 예외캐치는 for문 안에서 catch하고 실패한 로그는 파일에 로깅
                CommonLogger.LogError(e, "[LogDB] PostFuncAsync Unhandled Exception");
            }
        }

        /// <summary>
        /// 파일 덤프 Fallback: 단일 시간대 파일에 Append하여 파일 과다 생성 방지
        /// </summary>
        private static async Task WriteFallbackLogsToFileAsync(List<useraction_common_log> logs, ILogger CommonLogger)
        {
            if (logs == null || logs.Count == 0) return;

            try
            {
                string dirPath = "./Logs/_UAC";
                Directory.CreateDirectory(dirPath);

                // 시간 단위 단일 파일로 묶어서 기록 (예: 2026113011_fallback.uac)
                string fileName = Path.Combine(dirPath, $"{DateTime.Now:yyyyMMddHH}_fallback.uac");

                await using var fs = new FileStream(fileName, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                await using var sw = new StreamWriter(fs, Encoding.UTF8);

                foreach (var log in logs)
                {
                    string line = Newtonsoft.Json.JsonConvert.SerializeObject(log);
                    await sw.WriteLineAsync(line);
                }
            }
            catch (Exception ex)
            {
                // Fallback 파일 쓰기 실패 시 최소한 콘솔/기본 로거에는 남겨야 함
                CommonLogger.LogError(ex, "[LogDB] Fallback 파일 쓰기 실패");
            }
        }

    }
}
