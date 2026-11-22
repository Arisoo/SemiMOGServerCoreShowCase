namespace ServerCommon.Log
{

    public partial class ServerLogRepoConfig
    {
        public AWSIAM s3_keyinfo { get; set; }
        public string s3_bucketname { get; set; }
        public string s3_regionname { get; set; }

        /// <summary>
        /// / 로 시작하면 안됨
        /// </summary>
        public string pathrootname { get; set; }
    }
}
