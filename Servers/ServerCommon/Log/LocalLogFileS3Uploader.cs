using Amazon;
using Amazon.S3;
using Amazon.S3.Transfer;
using Microsoft.Extensions.Logging;

namespace ServerCommon.Log
{
    /// <summary>
    /// log4net 에 의해 생성된 파일들을 S3에 업로드하고 지운다.
    ///     만일 외부 프로그램에서 수행한다면 이 인스턴싱을 로그 생성 프로그램이 하지 말것
    /// </summary>
    public partial class LocalLogFileS3Uploader
    {
        // pathrootname + /serverip-port/{logs|uac|crash}/yyyy/MM/dd/ 여기에 info , error, debug   
        public ServerLogRepoConfig repconfig { get; set; }
        public string logpathroot { get; set; }
        public string srvname { get; set; }
        protected RegionEndpoint region { get; set; }
        public void SetRegionEndPoint(string name)
        {
            Type type = typeof(RegionEndpoint); // MyClass is static class with static properties            
            foreach (var p in type.GetFields())
            {
                if (p.Name == name)
                {
                    region = (RegionEndpoint)p.GetValue(null);
                    break;
                }
            }
        }

        System.Threading.Thread mainThread = null;
        public object sync_obj = new object();
        long updt_delay_secs = 60 * 5;

        DateTime start_dt = DateTime.UtcNow;

        DateTime up_dt = DateTime.UtcNow;

        Microsoft.Extensions.Logging.ILogger _logger;

        const string dumdumlogstr = "LocalLogFileUploader do";

        public void Start(Microsoft.Extensions.Logging.ILoggerFactory logger)
        {
            // 시작하자마자 업로드하면 그러니..?
            up_dt = DateTime.UtcNow.AddSeconds(-updt_delay_secs);
            //var lip = Utils.GetLocalIPAddress();

            _logger = logger.CreateLogger(nameof(LocalLogFileS3Uploader));
            if (null == mainThread)
            {
                mainThread = new System.Threading.Thread(Loop);
                mainThread.Start();
            }

        }

        private async void Loop()
        {

            _logger.LogInformation("LocalLogFileUploader Start");
            while (true)
            {
                try
                {
                    // Loop() 는 Thread에 의해 실행된다. async 를 붙인건 await를 쓰기 위함. 그래도 Thread.Sleep() 보다는 await 쓰는것이 좋다.
                    //Thread.Sleep(1000);
                    await Task.Delay(1000);


                    if (updt_delay_secs <= (DateTime.UtcNow - up_dt).TotalSeconds)
                    {
                        try
                        {
                            // 오랫동안 기록이 안되면 롤링이 안되서 롤링을 한번 시켜준다?                            
                            _logger.LogInformation(dumdumlogstr);
                            _logger.LogError(dumdumlogstr);
                            _logger.LogDebug(dumdumlogstr);
                            await procLogs();
                            await procCrashs();
                            await procUACs();

                        }
                        catch { }
                        finally { up_dt = DateTime.UtcNow; }
                    }

                }
                catch (Exception ex)
                {

                }
            }
        }

        public DateTime mkDTFromString(string str)
        {
            var y = int.Parse(str.Substring(0, 4));
            var m = int.Parse(str.Substring(4, 2));
            var d = int.Parse(str.Substring(6, 2));
            return new DateTime(y, m, d);
        }

        protected async Task procLogs()
        {
            try
            {
                DirectoryInfo dir = new DirectoryInfo(logpathroot);
                FileInfo[] files = dir.GetFiles();

                foreach (FileInfo file in files)
                {
                    _logger.LogInformation($"LLU {file.FullName} Start");
                    // 10초 텀을 주자.
                    Thread.Sleep(1000 * 1);
                    try
                    {
                        // 날짜가 포함되지 않은 파일은 실제 사용중인 로그이기에 업로드 하면 안된다.
                        if (file.Name.Contains("perf")) continue;
                        switch (file.Name.ToLower())
                        {
                            case "debug.log":
                            case "info.log":
                            case "err.log":
                                continue;
                        }

                        switch (file.Name.ToLower()[0])
                        {
                            case 'e':
                                {
                                    var pn = file.Name.ToLower().Replace("err", "");
                                    var dt = mkDTFromString(pn);

                                    string fn = $"{repconfig.pathrootname}/{srvname}/Logs/{dt.Year}/{dt.Month}/{dt.Day}/{file.Name}";

                                    //TransferUtilityConfig tuc = new TransferUtilityConfig();

                                    //using (var client = new TransferUtility(repconfig.s3_keyinfo.accesskeyid, repconfig.s3_keyinfo.secretkey, region))
                                    //{
                                    //	client.Upload(file.FullName, repconfig.s3_bucketname, fn);
                                    //}
                                    uploadfile(fn, file);

                                    // 저게 진짜 업로드 다 된게 아니라는... 에이 몰라...
                                    File.Delete(file.FullName);
                                }
                                break;

                            case 'i':
                                {
                                    var pn = file.Name.ToLower().Replace("info", "");
                                    var dt = mkDTFromString(pn);

                                    string fn = $"{repconfig.pathrootname}/{srvname}/Logs/{dt.Year}/{dt.Month}/{dt.Day}/{file.Name}";

                                    //using (var client = new TransferUtility(repconfig.s3_keyinfo.accesskeyid, repconfig.s3_keyinfo.secretkey, region))
                                    //{
                                    //	client.Upload(file.FullName, repconfig.s3_bucketname, fn);
                                    //}
                                    uploadfile(fn, file);

                                    File.Delete(file.FullName);
                                }
                                break;

                            case 'd':
                                {
                                    var pn = file.Name.ToLower().Replace("debug", "");
                                    var dt = mkDTFromString(pn);

                                    string fn = $"{repconfig.pathrootname}/{srvname}/Logs/{dt.Year}/{dt.Month}/{dt.Day}/{file.Name}";

                                    //using (var client = new TransferUtility(repconfig.s3_keyinfo.accesskeyid, repconfig.s3_keyinfo.secretkey, region))
                                    //{
                                    //	client.Upload(file.FullName, repconfig.s3_bucketname, fn);
                                    //}
                                    uploadfile(fn, file);

                                    File.Delete(file.FullName);
                                }
                                break;
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogInformation($"LLU {file.FullName} {ex.Message} {ex.StackTrace}");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogInformation($"LLU fatal {ex.Message} {ex.StackTrace}");
            }
        }

        protected async Task procCrashs()
        {
            try
            {
                DirectoryInfo dir = new DirectoryInfo(logpathroot + "/crash");
                FileInfo[] files = dir.GetFiles();

                foreach (FileInfo file in files)
                {
                    // 10초 텀을 주자.
                    Thread.Sleep(1000 * 10);
                    try
                    {
                        var dt = file.CreationTime;

                        string fn = $"{repconfig.pathrootname}/{srvname}/Crash/{dt.Year}/{dt.Month}/{dt.Day}/{file.Name}";

                        using (var client = new TransferUtility(repconfig.s3_keyinfo.accesskeyid, repconfig.s3_keyinfo.secretkey, region))
                        {
                            client.Upload(file.FullName, repconfig.s3_bucketname, fn);
                        }

                        File.Delete(file.FullName);

                    }
                    catch (Exception ex)
                    {
                    }
                }
            }
            catch (Exception ex)
            {

            }
        }

        protected async Task procUACs()
        {
            //_UAC
            try
            {
                DirectoryInfo dir = new DirectoryInfo(logpathroot + "/_UAC");
                FileInfo[] files = dir.GetFiles();

                foreach (FileInfo file in files)
                {
                    try
                    {
                        var dt = file.CreationTime;

                        string fn = $"{repconfig.pathrootname}/{srvname}/UAC/{dt.Year}/{dt.Month}/{dt.Day}/{file.Name}";

                        using (var client = new TransferUtility(repconfig.s3_keyinfo.accesskeyid, repconfig.s3_keyinfo.secretkey, region))
                        {
                            client.Upload(file.FullName, repconfig.s3_bucketname, fn);
                        }

                        File.Delete(file.FullName);

                    }
                    catch (Exception ex)
                    {
                    }
                }
            }
            catch (Exception ex)
            {

            }
        }


        protected void uploadfile(string fn, FileInfo file)
        {
            using (var client = new TransferUtility(repconfig.s3_keyinfo.accesskeyid, repconfig.s3_keyinfo.secretkey, region))
            {
                TransferUtilityUploadRequest fileTransferUtilityRequest = new TransferUtilityUploadRequest
                {
                    BucketName = repconfig.s3_bucketname,
                    FilePath = file.FullName,
                    StorageClass = S3StorageClass.ReducedRedundancy,
                    PartSize = 1024 * 1024 * 5, // 
                    Key = fn
                };

                client.Upload(fileTransferUtilityRequest);
            }

            //using (var client = new TransferUtility(repconfig.s3_keyinfo.accesskeyid, repconfig.s3_keyinfo.secretkey, region))
            //{
            //    client.Upload(file.FullName, repconfig.s3_bucketname, fn);
            //}
        }

    }
}
