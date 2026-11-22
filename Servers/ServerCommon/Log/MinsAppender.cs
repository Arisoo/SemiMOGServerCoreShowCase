using log4net.Appender;
using log4net.Core;
using log4net.Util;
using System.Collections;
using System.Globalization;

namespace ServerCommon.Log
{
    /// <summary>
    /// log4net 10분 단위 파일로거, 10분 단위로 파일을 분리 한다.
    ///     log4net.config <appender name="errorAppender" type="CoreCommon.Log.TenMinRollingFileAppender"> 형태로 정의해서 사용
    /// </summary>

    public class TenMinRollingFileAppender : FileAppender
    {
        //
        // 요약:
        //     Style of rolling to use
        //
        // 설명:
        //     Style of rolling to use
        public enum RollingMode
        {
            //
            // 요약:
            //     Roll files once per program execution
            //
            // 설명:
            //     Roll files once per program execution. Well really once each time this appender
            //     is configured.
            //     Setting this option also sets AppendToFile to false on the RollingFileAppender,
            //     otherwise this appender would just be a normal file appender.
            Once,
            //
            // 요약:
            //     Roll files based only on the size of the file
            Size,
            //
            // 요약:
            //     Roll files based only on the date
            Date,
            //
            // 요약:
            //     Roll files based on both the size and date of the file
            Composite
        }

        //
        // 요약:
        //     The code assumes that the following 'time' constants are in a increasing sequence.
        //
        // 설명:
        //     The code assumes that the following 'time' constants are in a increasing sequence.
        protected enum RollPoint
        {
            //
            // 요약:
            //     Roll the log not based on the date
            InvalidRollPoint = -1,
            //
            // 요약:
            //     Roll the log for each minute
            TopOfMinute,
            //
            // 요약:
            //     Roll the log for each hour
            TopOfHour,
            //
            // 요약:
            //     Roll the log twice a day (midday and midnight)
            HalfDay,
            //
            // 요약:
            //     Roll the log each day (midnight)
            TopOfDay,
            //
            // 요약:
            //     Roll the log each week
            TopOfWeek,
            //
            // 요약:
            //     Roll the log each month
            TopOfMonth
        }

        //
        // 요약:
        //     This interface is used to supply Date/Time information to the log4net.Appender.RollingFileAppender.
        //
        // 설명:
        //     This interface is used to supply Date/Time information to the log4net.Appender.RollingFileAppender.
        //     Used primarily to allow test classes to plug themselves in so they can supply
        //     test date/times.
        public interface IDateTime
        {
            //
            // 요약:
            //     Gets the current time.
            //
            // 값:
            //     The current time.
            //
            // 설명:
            //     Gets the current time.
            DateTime Now { get; }
        }

        //
        // 요약:
        //     Default implementation of log4net.Appender.RollingFileAppender.IDateTime that
        //     returns the current time.
        private class LocalDateTime : IDateTime
        {
            //
            // 요약:
            //     Gets the current time.
            //
            // 값:
            //     The current time.
            //
            // 설명:
            //     Gets the current time.
            public DateTime Now => DateTime.Now;
        }

        //
        // 요약:
        //     Implementation of log4net.Appender.RollingFileAppender.IDateTime that returns
        //     the current time as the coordinated universal time (UTC).
        private class UniversalDateTime : IDateTime
        {
            //
            // 요약:
            //     Gets the current time.
            //
            // 값:
            //     The current time.
            //
            // 설명:
            //     Gets the current time.
            public DateTime Now => DateTime.UtcNow;
        }

        //
        // 요약:
        //     The fully qualified type of the RollingFileAppender class.
        //
        // 설명:
        //     Used by the internal logger to record the Type of the log message.
        private static readonly Type declaringType = typeof(RollingFileAppender);

        //
        // 요약:
        //     This object supplies the current date/time. Allows test code to plug in a method
        //     to control this class when testing date/time based rolling. The default implementation
        //     uses the underlying value of DateTime.Now.
        private IDateTime m_dateTime;

        //
        // 요약:
        //     The date pattern. By default, the pattern is set to ".yyyy-MM-dd" meaning daily
        //     rollover.
        private string m_datePattern = ".yyyy-MM-dd";

        //
        // 요약:
        //     The actual formatted filename that is currently being written to or will be the
        //     file transferred to on roll over (based on staticLogFileName).
        private string m_scheduledFilename;

        //
        // 요약:
        //     The timestamp when we shall next recompute the filename.
        private DateTime m_nextCheck = DateTime.MaxValue;

        //
        // 요약:
        //     Holds date of last roll over
        private DateTime m_now;

        //
        // 요약:
        //     The type of rolling done
        private RollPoint m_rollPoint;

        //
        // 요약:
        //     The default maximum file size is 10MB
        private long m_maxFileSize = 10485760L;

        //
        // 요약:
        //     There is zero backup files by default
        private int m_maxSizeRollBackups;

        //
        // 요약:
        //     How many sized based backups have been made so far
        private int m_curSizeRollBackups;

        //
        // 요약:
        //     The rolling file count direction.
        private int m_countDirection = -1;

        //
        // 요약:
        //     The rolling mode used in this appender.
        private RollingMode m_rollingStyle = RollingMode.Composite;

        //
        // 요약:
        //     Cache flag set if we are rolling by date.
        private bool m_rollDate = true;

        //
        // 요약:
        //     Cache flag set if we are rolling by size.
        private bool m_rollSize = true;

        //
        // 요약:
        //     Value indicating whether to always log to the same file.
        private bool m_staticLogFileName = true;

        //
        // 요약:
        //     Value indicating whether to preserve the file name extension when rolling.
        private bool m_preserveLogFileNameExtension;

        //
        // 요약:
        //     FileName provided in configuration. Used for rolling properly
        private string m_baseFileName;

        //
        // 요약:
        //     A mutex that is used to lock rolling of files.
        private Mutex m_mutexForRolling;

        //
        // 요약:
        //     The 1st of January 1970 in UTC
        private static readonly DateTime s_date1970 = new DateTime(1970, 1, 1);

        //
        // 요약:
        //     Gets or sets the strategy for determining the current date and time. The default
        //     implementation is to use LocalDateTime which internally calls through to DateTime.Now.
        //     DateTime.UtcNow may be used on frameworks newer than .NET 1.0 by specifying log4net.Appender.RollingFileAppender.UniversalDateTime.
        //
        // 값:
        //     An implementation of the log4net.Appender.RollingFileAppender.IDateTime interface
        //     which returns the current date and time.
        //
        // 설명:
        //     Gets or sets the log4net.Appender.RollingFileAppender.IDateTime used to return
        //     the current date and time.
        //     There are two built strategies for determining the current date and time, log4net.Appender.RollingFileAppender.LocalDateTime
        //     and log4net.Appender.RollingFileAppender.UniversalDateTime.
        //     The default strategy is log4net.Appender.RollingFileAppender.LocalDateTime.
        public IDateTime DateTimeStrategy
        {
            get
            {
                return m_dateTime;
            }
            set
            {
                m_dateTime = value;
            }
        }

        //
        // 요약:
        //     Gets or sets the date pattern to be used for generating file names when rolling
        //     over on date.
        //
        // 값:
        //     The date pattern to be used for generating file names when rolling over on date.
        //
        // 설명:
        //     Takes a string in the same format as expected by log4net.DateFormatter.SimpleDateFormatter.
        //     This property determines the rollover schedule when rolling over on date.
        public string DatePattern
        {
            get
            {
                return m_datePattern;
            }
            set
            {
                m_datePattern = value;
            }
        }

        //
        // 요약:
        //     Gets or sets the maximum number of backup files that are kept before the oldest
        //     is erased.
        //
        // 값:
        //     The maximum number of backup files that are kept before the oldest is erased.
        //
        // 설명:
        //     If set to zero, then there will be no backup files and the log file will be truncated
        //     when it reaches log4net.Appender.RollingFileAppender.MaxFileSize.
        //     If a negative number is supplied then no deletions will be made. Note that this
        //     could result in very slow performance as a large number of files are rolled over
        //     unless log4net.Appender.RollingFileAppender.CountDirection is used.
        //     The maximum applies to each time based group of files and not the total.
        public int MaxSizeRollBackups
        {
            get
            {
                return m_maxSizeRollBackups;
            }
            set
            {
                m_maxSizeRollBackups = value;
            }
        }

        //
        // 요약:
        //     Gets or sets the maximum size that the output file is allowed to reach before
        //     being rolled over to backup files.
        //
        // 값:
        //     The maximum size in bytes that the output file is allowed to reach before being
        //     rolled over to backup files.
        //
        // 설명:
        //     This property is equivalent to log4net.Appender.RollingFileAppender.MaximumFileSize
        //     except that it is required for differentiating the setter taking a System.Int64
        //     argument from the setter taking a System.String argument.
        //     The default maximum file size is 10MB (10*1024*1024).
        public long MaxFileSize
        {
            get
            {
                return m_maxFileSize;
            }
            set
            {
                m_maxFileSize = value;
            }
        }

        //
        // 요약:
        //     Gets or sets the maximum size that the output file is allowed to reach before
        //     being rolled over to backup files.
        //
        // 값:
        //     The maximum size that the output file is allowed to reach before being rolled
        //     over to backup files.
        //
        // 설명:
        //     This property allows you to specify the maximum size with the suffixes "KB",
        //     "MB" or "GB" so that the size is interpreted being expressed respectively in
        //     kilobytes, megabytes or gigabytes.
        //     For example, the value "10KB" will be interpreted as 10240 bytes.
        //     The default maximum file size is 10MB.
        //     If you have the option to set the maximum file size programmatically consider
        //     using the log4net.Appender.RollingFileAppender.MaxFileSize property instead as
        //     this allows you to set the size in bytes as a System.Int64.
        public string MaximumFileSize
        {
            get
            {
                return m_maxFileSize.ToString(NumberFormatInfo.InvariantInfo);
            }
            set
            {
                m_maxFileSize = OptionConverter.ToFileSize(value, m_maxFileSize + 1);
            }
        }

        //
        // 요약:
        //     Gets or sets the rolling file count direction.
        //
        // 값:
        //     The rolling file count direction.
        //
        // 설명:
        //     Indicates if the current file is the lowest numbered file or the highest numbered
        //     file.
        //     By default newer files have lower numbers (log4net.Appender.RollingFileAppender.CountDirection
        //     < 0), i.e. log.1 is most recent, log.5 is the 5th backup, etc...
        //     log4net.Appender.RollingFileAppender.CountDirection >= 0 does the opposite i.e.
        //     log.1 is the first backup made, log.5 is the 5th backup made, etc. For infinite
        //     backups use log4net.Appender.RollingFileAppender.CountDirection >= 0 to reduce
        //     rollover costs.
        //     The default file count direction is -1.
        public int CountDirection
        {
            get
            {
                return m_countDirection;
            }
            set
            {
                m_countDirection = value;
            }
        }

        //
        // 요약:
        //     Gets or sets the rolling style.
        //
        // 값:
        //     The rolling style.
        //
        // 설명:
        //     The default rolling style is log4net.Appender.RollingFileAppender.RollingMode.Composite.
        //     When set to log4net.Appender.RollingFileAppender.RollingMode.Once this appender's
        //     log4net.Appender.FileAppender.AppendToFile property is set to false, otherwise
        //     the appender would append to a single file rather than rolling the file each
        //     time it is opened.
        public RollingMode RollingStyle
        {
            get
            {
                return m_rollingStyle;
            }
            set
            {
                m_rollingStyle = value;
                switch (m_rollingStyle)
                {
                    case RollingMode.Once:
                        m_rollDate = false;
                        m_rollSize = false;
                        base.AppendToFile = false;
                        break;
                    case RollingMode.Size:
                        m_rollDate = false;
                        m_rollSize = true;
                        break;
                    case RollingMode.Date:
                        m_rollDate = true;
                        m_rollSize = false;
                        break;
                    case RollingMode.Composite:
                        m_rollDate = true;
                        m_rollSize = true;
                        break;
                }
            }
        }

        //
        // 요약:
        //     Gets or sets a value indicating whether to preserve the file name extension when
        //     rolling.
        //
        // 값:
        //     true if the file name extension should be preserved.
        //
        // 설명:
        //     By default file.log is rolled to file.log.yyyy-MM-dd or file.log.curSizeRollBackup.
        //     However, under Windows the new file name will loose any program associations
        //     as the extension is changed. Optionally file.log can be renamed to file.yyyy-MM-dd.log
        //     or file.curSizeRollBackup.log to maintain any program associations.
        public bool PreserveLogFileNameExtension
        {
            get
            {
                return m_preserveLogFileNameExtension;
            }
            set
            {
                m_preserveLogFileNameExtension = value;
            }
        }

        //
        // 요약:
        //     Gets or sets a value indicating whether to always log to the same file.
        //
        // 값:
        //     true if always should be logged to the same file, otherwise false.
        //
        // 설명:
        //     By default file.log is always the current file. Optionally file.log.yyyy-mm-dd
        //     for current formatted datePattern can by the currently logging file (or file.log.curSizeRollBackup
        //     or even file.log.yyyy-mm-dd.curSizeRollBackup).
        //     This will make time based rollovers with a large number of backups much faster
        //     as the appender it won't have to rename all the backups!
        public bool StaticLogFileName
        {
            get
            {
                return m_staticLogFileName;
            }
            set
            {
                m_staticLogFileName = value;
            }
        }

        //
        // 요약:
        //     Initializes a new instance of the log4net.Appender.RollingFileAppender class.
        //
        // 설명:
        //     Default constructor.
        public TenMinRollingFileAppender()
        {
        }

        //
        // 요약:
        //     Cleans up all resources used by this appender.
        ~TenMinRollingFileAppender()
        {
            if (m_mutexForRolling != null)
            {
                m_mutexForRolling.Dispose();
                m_mutexForRolling = null;
            }
        }

        //
        // 요약:
        //     Sets the quiet writer being used.
        //
        // 매개 변수:
        //   writer:
        //     the writer to set
        //
        // 설명:
        //     This method can be overridden by sub classes.
        protected override void SetQWForFiles(TextWriter writer)
        {
            base.QuietWriter = new CountingQuietTextWriter(writer, ErrorHandler);
        }

        //
        // 요약:
        //     Write out a logging event.
        //
        // 매개 변수:
        //   loggingEvent:
        //     the event to write to file.
        //
        // 설명:
        //     Handles append time behavior for RollingFileAppender. This checks if a roll over
        //     either by date (checked first) or time (checked second) is need and then appends
        //     to the file last.
        protected override void Append(LoggingEvent loggingEvent)
        {
            AdjustFileBeforeAppend();
            base.Append(loggingEvent);
        }

        //
        // 요약:
        //     Write out an array of logging events.
        //
        // 매개 변수:
        //   loggingEvents:
        //     the events to write to file.
        //
        // 설명:
        //     Handles append time behavior for RollingFileAppender. This checks if a roll over
        //     either by date (checked first) or time (checked second) is need and then appends
        //     to the file last.
        protected override void Append(LoggingEvent[] loggingEvents)
        {
            AdjustFileBeforeAppend();
            base.Append(loggingEvents);
        }

        //
        // 요약:
        //     Performs any required rolling before outputting the next event
        //
        // 설명:
        //     Handles append time behavior for RollingFileAppender. This checks if a roll over
        //     either by date (checked first) or time (checked second) is need and then appends
        //     to the file last.
        protected virtual void AdjustFileBeforeAppend()
        {
            try
            {
                if (m_mutexForRolling != null)
                {
                    m_mutexForRolling.WaitOne();
                }

                if (m_rollDate)
                {
                    DateTime now = m_dateTime.Now;
                    if (now >= m_nextCheck)
                    {
                        m_now = now;
                        m_nextCheck = NextCheckDate(m_now, m_rollPoint);
                        RollOverTime(fileIsOpen: true);
                    }
                }

                if (m_rollSize && File != null && ((CountingQuietTextWriter)base.QuietWriter).Count >= m_maxFileSize)
                {
                    RollOverSize();
                }
            }
            finally
            {
                if (m_mutexForRolling != null)
                {
                    m_mutexForRolling.ReleaseMutex();
                }
            }
        }

        //
        // 요약:
        //     Creates and opens the file for logging. If log4net.Appender.RollingFileAppender.StaticLogFileName
        //     is false then the fully qualified name is determined and used.
        //
        // 매개 변수:
        //   fileName:
        //     the name of the file to open
        //
        //   append:
        //     true to append to existing file
        //
        // 설명:
        //     This method will ensure that the directory structure for the fileName specified
        //     exists.
        protected override void OpenFile(string fileName, bool append)
        {
            lock (this)
            {
                fileName = GetNextOutputFileName(fileName);
                long count = 0L;
                if (append)
                {
                    using (base.SecurityContext.Impersonate(this))
                    {
                        if (System.IO.File.Exists(fileName))
                        {
                            count = new FileInfo(fileName).Length;
                        }
                    }
                }
                else if (LogLog.IsErrorEnabled && m_maxSizeRollBackups != 0 && FileExists(fileName))
                {
                    LogLog.Error(declaringType, "RollingFileAppender: INTERNAL ERROR. Append is False but OutputFile [" + fileName + "] already exists.");
                }

                if (!m_staticLogFileName)
                {
                    m_scheduledFilename = fileName;
                }

                base.OpenFile(fileName, append);
                ((CountingQuietTextWriter)base.QuietWriter).Count = count;
            }
        }

        //
        // 요약:
        //     Get the current output file name
        //
        // 매개 변수:
        //   fileName:
        //     the base file name
        //
        // 반환 값:
        //     the output file name
        //
        // 설명:
        //     The output file name is based on the base fileName specified. If log4net.Appender.RollingFileAppender.StaticLogFileName
        //     is set then the output file name is the same as the base file passed in. Otherwise
        //     the output file depends on the date pattern, on the count direction or both.
        protected string GetNextOutputFileName(string fileName)
        {
            if (!m_staticLogFileName)
            {
                fileName = fileName.Trim();
                if (m_rollDate)
                {
                    fileName = CombinePath(fileName, m_now.ToString(m_datePattern, DateTimeFormatInfo.InvariantInfo));
                }

                if (m_countDirection >= 0)
                {
                    fileName = CombinePath(fileName, "." + m_curSizeRollBackups);
                }
            }

            return fileName;
        }

        //
        // 요약:
        //     Determines curSizeRollBackups (only within the current roll point)
        private void DetermineCurSizeRollBackups()
        {
            m_curSizeRollBackups = 0;
            string text = null;
            string baseFile = null;
            using (base.SecurityContext.Impersonate(this))
            {
                text = Path.GetFullPath(m_baseFileName);
                baseFile = Path.GetFileName(text);
            }

            ArrayList existingFiles = GetExistingFiles(text);
            InitializeRollBackups(baseFile, existingFiles);
            LogLog.Debug(declaringType, "curSizeRollBackups starts at [" + m_curSizeRollBackups + "]");
        }

        //
        // 요약:
        //     Generates a wildcard pattern that can be used to find all files that are similar
        //     to the base file name.
        //
        // 매개 변수:
        //   baseFileName:
        private string GetWildcardPatternForFile(string baseFileName)
        {
            if (m_preserveLogFileNameExtension)
            {
                return Path.GetFileNameWithoutExtension(baseFileName) + "*" + Path.GetExtension(baseFileName);
            }

            return baseFileName + "*";
        }

        //
        // 요약:
        //     Builds a list of filenames for all files matching the base filename plus a file
        //     pattern.
        //
        // 매개 변수:
        //   baseFilePath:
        private ArrayList GetExistingFiles(string baseFilePath)
        {
            ArrayList arrayList = new ArrayList();
            string text = null;
            using (base.SecurityContext.Impersonate(this))
            {
                string fullPath = Path.GetFullPath(baseFilePath);
                text = Path.GetDirectoryName(fullPath);
                if (Directory.Exists(text))
                {
                    string fileName = Path.GetFileName(fullPath);
                    string[] files = Directory.GetFiles(text, GetWildcardPatternForFile(fileName));
                    if (files != null)
                    {
                        for (int i = 0; i < files.Length; i++)
                        {
                            string fileName2 = Path.GetFileName(files[i]);
                            if (fileName2.StartsWith(Path.GetFileNameWithoutExtension(fileName)))
                            {
                                arrayList.Add(fileName2);
                            }
                        }
                    }
                }
            }

            LogLog.Debug(declaringType, "Searched for existing files in [" + text + "]");
            return arrayList;
        }

        //
        // 요약:
        //     Initiates a roll over if needed for crossing a date boundary since the last run.
        private void RollOverIfDateBoundaryCrossing()
        {
            if (m_staticLogFileName && m_rollDate && FileExists(m_baseFileName))
            {
                DateTime dateTime;
                using (base.SecurityContext.Impersonate(this))
                {
                    dateTime = ((!(DateTimeStrategy is UniversalDateTime)) ? System.IO.File.GetLastWriteTime(m_baseFileName) : System.IO.File.GetLastWriteTimeUtc(m_baseFileName));
                }

                LogLog.Debug(declaringType, "[" + dateTime.ToString(m_datePattern, DateTimeFormatInfo.InvariantInfo) + "] vs. [" + m_now.ToString(m_datePattern, DateTimeFormatInfo.InvariantInfo) + "]");
                if (!dateTime.ToString(m_datePattern, DateTimeFormatInfo.InvariantInfo).Equals(m_now.ToString(m_datePattern, DateTimeFormatInfo.InvariantInfo)))
                {
                    m_scheduledFilename = CombinePath(m_baseFileName, dateTime.ToString(m_datePattern, DateTimeFormatInfo.InvariantInfo));
                    LogLog.Debug(declaringType, "Initial roll over to [" + m_scheduledFilename + "]");
                    RollOverTime(fileIsOpen: false);
                    LogLog.Debug(declaringType, "curSizeRollBackups after rollOver at [" + m_curSizeRollBackups + "]");
                }
            }
        }

        //
        // 요약:
        //     Initializes based on existing conditions at time of log4net.Appender.RollingFileAppender.ActivateOptions.
        //
        // 설명:
        //     Initializes based on existing conditions at time of log4net.Appender.RollingFileAppender.ActivateOptions.
        //     The following is done
        //     • determine curSizeRollBackups (only within the current roll point)
        //     • initiates a roll over if needed for crossing a date boundary since the last
        //     run.
        protected void ExistingInit()
        {
            DetermineCurSizeRollBackups();
            RollOverIfDateBoundaryCrossing();
            if (base.AppendToFile)
            {
                return;
            }

            bool flag = false;
            string nextOutputFileName = GetNextOutputFileName(m_baseFileName);
            using (base.SecurityContext.Impersonate(this))
            {
                flag = System.IO.File.Exists(nextOutputFileName);
            }

            if (flag)
            {
                if (m_maxSizeRollBackups == 0)
                {
                    LogLog.Debug(declaringType, "Output file [" + nextOutputFileName + "] already exists. MaxSizeRollBackups is 0; cannot roll. Overwriting existing file.");
                    return;
                }

                LogLog.Debug(declaringType, "Output file [" + nextOutputFileName + "] already exists. Not appending to file. Rolling existing file out of the way.");
                RollOverRenameFiles(nextOutputFileName);
            }
        }

        //
        // 요약:
        //     Does the work of bumping the 'current' file counter higher to the highest count
        //     when an incremental file name is seen. The highest count is either the first
        //     file (when count direction is greater than 0) or the last file (when count direction
        //     less than 0). In either case, we want to know the highest count that is present.
        //
        // 매개 변수:
        //   baseFile:
        //
        //   curFileName:
        private void InitializeFromOneFile(string baseFile, string curFileName)
        {
            if (!curFileName.StartsWith(Path.GetFileNameWithoutExtension(baseFile)) || curFileName.Equals(baseFile))
            {
                return;
            }

            if (m_rollDate && !m_staticLogFileName)
            {
                string text = m_dateTime.Now.ToString(m_datePattern, DateTimeFormatInfo.InvariantInfo);
                string value = (m_preserveLogFileNameExtension ? (Path.GetFileNameWithoutExtension(baseFile) + text) : (baseFile + text));
                string value2 = (m_preserveLogFileNameExtension ? Path.GetExtension(baseFile) : "");
                if (!curFileName.StartsWith(value) || !curFileName.EndsWith(value2))
                {
                    LogLog.Debug(declaringType, "Ignoring file [" + curFileName + "] because it is from a different date period");
                    return;
                }
            }

            try
            {
                int backUpIndex = GetBackUpIndex(curFileName);
                if (backUpIndex <= m_curSizeRollBackups)
                {
                    return;
                }

                if (m_maxSizeRollBackups != 0)
                {
                    if (-1 == m_maxSizeRollBackups)
                    {
                        m_curSizeRollBackups = backUpIndex;
                    }
                    else if (m_countDirection >= 0)
                    {
                        m_curSizeRollBackups = backUpIndex;
                    }
                    else if (backUpIndex <= m_maxSizeRollBackups)
                    {
                        m_curSizeRollBackups = backUpIndex;
                    }
                }

                LogLog.Debug(declaringType, "File name [" + curFileName + "] moves current count to [" + m_curSizeRollBackups + "]");
            }
            catch (FormatException)
            {
                LogLog.Debug(declaringType, "Encountered a backup file not ending in .x [" + curFileName + "]");
            }
        }

        //
        // 요약:
        //     Attempts to extract a number from the end of the file name that indicates the
        //     number of the times the file has been rolled over.
        //
        // 매개 변수:
        //   curFileName:
        //
        // 설명:
        //     Certain date pattern extensions like yyyyMMdd will be parsed as valid backup
        //     indexes.
        private int GetBackUpIndex(string curFileName)
        {
            int val = -1;
            string text = curFileName;
            if (m_preserveLogFileNameExtension)
            {
                text = Path.GetFileNameWithoutExtension(text);
            }

            int num = text.LastIndexOf(".");
            if (num > 0)
            {
                SystemInfo.TryParse(text.Substring(num + 1), out val);
            }

            return val;
        }

        //
        // 요약:
        //     Takes a list of files and a base file name, and looks for 'incremented' versions
        //     of the base file. Bumps the max count up to the highest count seen.
        //
        // 매개 변수:
        //   baseFile:
        //
        //   arrayFiles:
        private void InitializeRollBackups(string baseFile, ArrayList arrayFiles)
        {
            if (arrayFiles == null)
            {
                return;
            }

            string baseFile2 = baseFile.ToLowerInvariant();
            foreach (string arrayFile in arrayFiles)
            {
                InitializeFromOneFile(baseFile2, arrayFile.ToLowerInvariant());
            }
        }

        //
        // 요약:
        //     Calculates the RollPoint for the datePattern supplied.
        //
        // 매개 변수:
        //   datePattern:
        //     the date pattern to calculate the check period for
        //
        // 반환 값:
        //     The RollPoint that is most accurate for the date pattern supplied
        //
        // 설명:
        //     Essentially the date pattern is examined to determine what the most suitable
        //     roll point is. The roll point chosen is the roll point with the smallest period
        //     that can be detected using the date pattern supplied. i.e. if the date pattern
        //     only outputs the year, month, day and hour then the smallest roll point that
        //     can be detected would be and hourly roll point as minutes could not be detected.
        private RollPoint ComputeCheckPeriod(string datePattern)
        {
            DateTime dateTime = s_date1970;
            string text = dateTime.ToString(datePattern, DateTimeFormatInfo.InvariantInfo);
            for (int i = 0; i <= 5; i++)
            {
                string text2 = NextCheckDate(s_date1970, (RollPoint)i).ToString(datePattern, DateTimeFormatInfo.InvariantInfo);
                LogLog.Debug(declaringType, "Type = [" + i + "], r0 = [" + text + "], r1 = [" + text2 + "]");
                if (text != null && text2 != null && !text.Equals(text2))
                {
                    return (RollPoint)i;
                }
            }

            return RollPoint.InvalidRollPoint;
        }

        /// <summary>
        /// Logging.AddLog4Net("log4net.config"); 을 하면 실행된다.
        /// 
        /// </summary>
        /// <exception cref="ArgumentException"></exception>
        public override void ActivateOptions()
        {
            if (m_dateTime == null)
            {
                m_dateTime = new LocalDateTime();
            }

            // 대상 파일의 수정날짜를 검사하여, Append가 발생시 rolling 되게!
            try 
            {
                string realFullPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, File);
                if (System.IO.File.Exists(realFullPath))
                {
                    DateTime lastWriteTime = System.IO.File.GetLastWriteTime(realFullPath);
                    //m_dateTime = new LocalDateTime()
                    m_now = lastWriteTime;
                }
                else
                    m_now = m_dateTime.Now;
            }
            catch (Exception ex) 
            {
                m_now = m_dateTime.Now;
            }

            if (m_rollDate && m_datePattern != null)
            {
                
                m_rollPoint = ComputeCheckPeriod(m_datePattern);
                if (m_rollPoint == RollPoint.InvalidRollPoint)
                {
                    throw new ArgumentException("Invalid RollPoint, unable to parse [" + m_datePattern + "]");
                }

                m_nextCheck = NextCheckDate(m_now, m_rollPoint);
            }
            else if (m_rollDate)
            {
                ErrorHandler.Error("Either DatePattern or rollingStyle options are not set for [" + base.Name + "].");
            }

            if (base.SecurityContext == null)
            {
                base.SecurityContext = SecurityContextProvider.DefaultProvider.CreateSecurityContext(this);
            }

            using (base.SecurityContext.Impersonate(this))
            {
                base.File = FileAppender.ConvertToFullPath(base.File.Trim());
                m_baseFileName = base.File;
            }

            m_mutexForRolling = new Mutex(initiallyOwned: false, m_baseFileName.Replace("\\", "_").Replace(":", "_").Replace("/", "_") + "_rolling");
            if (m_rollDate && File != null && m_scheduledFilename == null)
            {
                m_scheduledFilename = CombinePath(File, m_now.ToString(m_datePattern, DateTimeFormatInfo.InvariantInfo));
            }

            ExistingInit();
            base.ActivateOptions();
        }

        //
        // 매개 변수:
        //   path1:
        //
        //   path2:
        //     .1, .2, .3, etc.
        private string CombinePath(string path1, string path2)
        {
            path2 = m_nextCheck.ToString("yyyyMMdd-HHmm");
            string extension = Path.GetExtension(path1);
            if (m_preserveLogFileNameExtension && extension.Length > 0)
            {
                return Path.Combine(Path.GetDirectoryName(path1), Path.GetFileNameWithoutExtension(path1) + path2 + extension);
            }

            return path1 + path2;
        }

        //
        // 요약:
        //     Rollover the file(s) to date/time tagged file(s).
        //
        // 매개 변수:
        //   fileIsOpen:
        //     set to true if the file to be rolled is currently open
        //
        // 설명:
        //     Rollover the file(s) to date/time tagged file(s). Resets curSizeRollBackups.
        //     If fileIsOpen is set then the new file is opened (through SafeOpenFile).
        protected void RollOverTime(bool fileIsOpen)
        {
            if (m_staticLogFileName)
            {
                if (m_datePattern == null)
                {
                    ErrorHandler.Error("Missing DatePattern option in rollOver().");
                    return;
                }

                string path = m_now.ToString(m_datePattern, DateTimeFormatInfo.InvariantInfo);
                if (m_scheduledFilename.Equals(CombinePath(File, path)))
                {
                    ErrorHandler.Error("Compare " + m_scheduledFilename + " : " + CombinePath(File, path));
                    return;
                }

                if (fileIsOpen)
                {
                    CloseFile();
                }

                for (int i = 1; i <= m_curSizeRollBackups; i++)
                {
                    string fromFile = CombinePath(File, "." + i);
                    string toFile = CombinePath(m_scheduledFilename, "." + i);
                    RollFile(fromFile, toFile);
                }

                RollFile(File, m_scheduledFilename);
            }

            m_curSizeRollBackups = 0;
            m_scheduledFilename = CombinePath(File, m_now.ToString(m_datePattern, DateTimeFormatInfo.InvariantInfo));
            if (fileIsOpen)
            {
                SafeOpenFile(m_baseFileName, append: false);
            }
        }

        //
        // 요약:
        //     Renames file fromFile to file toFile.
        //
        // 매개 변수:
        //   fromFile:
        //     Name of existing file to roll.
        //
        //   toFile:
        //     New name for file.
        //
        // 설명:
        //     Renames file fromFile to file toFile. It also checks for existence of target
        //     file and deletes if it does.
        protected void RollFile(string fromFile, string toFile)
        {
            if (FileExists(fromFile))
            {
                DeleteFile(toFile);
                try
                {
                    LogLog.Debug(declaringType, "Moving [" + fromFile + "] -> [" + toFile + "]");
                    using (base.SecurityContext.Impersonate(this))
                    {
                        System.IO.File.Move(fromFile, toFile);
                    }
                }
                catch (Exception e)
                {
                    ErrorHandler.Error("Exception while rolling file [" + fromFile + "] -> [" + toFile + "]", e, ErrorCode.GenericFailure);
                }
            }
            else
            {
                LogLog.Warn(declaringType, "Cannot RollFile [" + fromFile + "] -> [" + toFile + "]. Source does not exist");
            }
        }

        //
        // 요약:
        //     Test if a file exists at a specified path
        //
        // 매개 변수:
        //   path:
        //     the path to the file
        //
        // 반환 값:
        //     true if the file exists
        //
        // 설명:
        //     Test if a file exists at a specified path
        protected bool FileExists(string path)
        {
            using (base.SecurityContext.Impersonate(this))
            {
                return System.IO.File.Exists(path);
            }
        }

        //
        // 요약:
        //     Deletes the specified file if it exists.
        //
        // 매개 변수:
        //   fileName:
        //     The file to delete.
        //
        // 설명:
        //     Delete a file if is exists. The file is first moved to a new filename then deleted.
        //     This allows the file to be removed even when it cannot be deleted, but it still
        //     can be moved.
        protected void DeleteFile(string fileName)
        {
            if (!FileExists(fileName))
            {
                return;
            }

            string text = fileName;
            string text2 = fileName + "." + Environment.TickCount + ".DeletePending";
            try
            {
                using (base.SecurityContext.Impersonate(this))
                {
                    System.IO.File.Move(fileName, text2);
                }

                text = text2;
            }
            catch (Exception exception)
            {
                LogLog.Debug(declaringType, "Exception while moving file to be deleted [" + fileName + "] -> [" + text2 + "]", exception);
            }

            try
            {
                using (base.SecurityContext.Impersonate(this))
                {
                    System.IO.File.Delete(text);
                }

                LogLog.Debug(declaringType, "Deleted file [" + fileName + "]");
            }
            catch (Exception ex)
            {
                if (text == fileName)
                {
                    ErrorHandler.Error("Exception while deleting file [" + text + "]", ex, ErrorCode.GenericFailure);
                }
                else
                {
                    LogLog.Debug(declaringType, "Exception while deleting temp file [" + text + "]", ex);
                }
            }
        }

        //
        // 요약:
        //     Implements file roll base on file size.
        //
        // 설명:
        //     If the maximum number of size based backups is reached (curSizeRollBackups ==
        //     maxSizeRollBackups) then the oldest file is deleted -- its index determined by
        //     the sign of countDirection. If countDirection < 0, then files {File.1, ..., File.curSizeRollBackups
        //     -1} are renamed to {File.2, ..., File.curSizeRollBackups}. Moreover, File is
        //     renamed File.1 and closed.
        //     A new file is created to receive further log output.
        //     If maxSizeRollBackups is equal to zero, then the File is truncated with no backup
        //     files created.
        //     If maxSizeRollBackups < 0, then File is renamed if needed and no files are deleted.
        protected void RollOverSize()
        {
            CloseFile();
            LogLog.Debug(declaringType, "rolling over count [" + ((CountingQuietTextWriter)base.QuietWriter).Count + "]");
            LogLog.Debug(declaringType, "maxSizeRollBackups [" + m_maxSizeRollBackups + "]");
            LogLog.Debug(declaringType, "curSizeRollBackups [" + m_curSizeRollBackups + "]");
            LogLog.Debug(declaringType, "countDirection [" + m_countDirection + "]");
            RollOverRenameFiles(File);
            if (!m_staticLogFileName && m_countDirection >= 0)
            {
                m_curSizeRollBackups++;
            }

            SafeOpenFile(m_baseFileName, append: false);
        }

        //
        // 요약:
        //     Implements file roll.
        //
        // 매개 변수:
        //   baseFileName:
        //     the base name to rename
        //
        // 설명:
        //     If the maximum number of size based backups is reached (curSizeRollBackups ==
        //     maxSizeRollBackups) then the oldest file is deleted -- its index determined by
        //     the sign of countDirection. If countDirection < 0, then files {File.1, ..., File.curSizeRollBackups
        //     -1} are renamed to {File.2, ..., File.curSizeRollBackups}.
        //     If maxSizeRollBackups is equal to zero, then the File is truncated with no backup
        //     files created.
        //     If maxSizeRollBackups < 0, then File is renamed if needed and no files are deleted.
        //     This is called by log4net.Appender.RollingFileAppender.RollOverSize to rename
        //     the files.
        protected void RollOverRenameFiles(string baseFileName)
        {
            if (m_maxSizeRollBackups == 0)
            {
                return;
            }

            if (m_countDirection < 0)
            {
                if (m_curSizeRollBackups == m_maxSizeRollBackups)
                {
                    DeleteFile(CombinePath(baseFileName, "." + m_maxSizeRollBackups));
                    m_curSizeRollBackups--;
                }

                for (int num = m_curSizeRollBackups; num >= 1; num--)
                {
                    RollFile(CombinePath(baseFileName, "." + num), CombinePath(baseFileName, "." + (num + 1)));
                }

                m_curSizeRollBackups++;
                RollFile(baseFileName, CombinePath(baseFileName, ".1"));
                return;
            }

            if (m_curSizeRollBackups >= m_maxSizeRollBackups && m_maxSizeRollBackups > 0)
            {
                int num2 = m_curSizeRollBackups - m_maxSizeRollBackups;
                if (m_staticLogFileName)
                {
                    num2++;
                }

                string text = baseFileName;
                if (!m_staticLogFileName)
                {
                    if (m_preserveLogFileNameExtension)
                    {
                        string extension = Path.GetExtension(text);
                        string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(text);
                        int num3 = fileNameWithoutExtension.LastIndexOf(".");
                        if (num3 >= 0)
                        {
                            text = fileNameWithoutExtension.Substring(0, num3) + extension;
                        }
                    }
                    else
                    {
                        int num4 = text.LastIndexOf(".");
                        if (num4 >= 0)
                        {
                            text = text.Substring(0, num4);
                        }
                    }
                }

                DeleteFile(CombinePath(text, "." + num2));
            }

            if (m_staticLogFileName)
            {
                m_curSizeRollBackups++;
                RollFile(baseFileName, CombinePath(baseFileName, "." + m_curSizeRollBackups));
            }
        }

        /// <summary>
        /// veruan2k@naver.com 이 부분에서 분단위 아펜더를 10분으로 수정해서 사용
        ///     이 부분만 수정하면 됨
        /// </summary>
        /// <param name="currentDateTime"></param>
        /// <param name="rollPoint"></param>
        /// <returns></returns>
        protected DateTime NextCheckDate(DateTime currentDateTime, RollPoint rollPoint)
        {
            DateTime result = currentDateTime;
            switch (rollPoint)
            {
                // 이 경우엔 1분마다인데, 여기서 10분마다로 수정해서 사용
                //  <datePattern value="yyyyMMdd-HHmm" /> 을 하면 여기에 매칭됨
                case RollPoint.TopOfMinute:
                    result = result.AddMilliseconds(-result.Millisecond);
                    result = result.AddSeconds(-result.Second).AddMinutes(10.0);
                    break;
                case RollPoint.TopOfHour:
                    result = result.AddMilliseconds(-result.Millisecond);
                    result = result.AddSeconds(-result.Second);
                    result = result.AddMinutes(-result.Minute).AddHours(1.0);
                    break;
                case RollPoint.HalfDay:
                    result = result.AddMilliseconds(-result.Millisecond);
                    result = result.AddSeconds(-result.Second);
                    result = result.AddMinutes(-result.Minute);
                    result = ((result.Hour >= 12) ? result.AddHours(-result.Hour).AddDays(1.0) : result.AddHours(12 - result.Hour));
                    break;
                case RollPoint.TopOfDay:
                    result = result.AddMilliseconds(-result.Millisecond);
                    result = result.AddSeconds(-result.Second);
                    result = result.AddMinutes(-result.Minute);
                    result = result.AddHours(-result.Hour).AddDays(1.0);
                    break;
                case RollPoint.TopOfWeek:
                    result = result.AddMilliseconds(-result.Millisecond);
                    result = result.AddSeconds(-result.Second);
                    result = result.AddMinutes(-result.Minute);
                    result = result.AddHours(-result.Hour);
                    result = result.AddDays((double)(7 - result.DayOfWeek));
                    break;
                case RollPoint.TopOfMonth:
                    result = result.AddMilliseconds(-result.Millisecond);
                    result = result.AddSeconds(-result.Second);
                    result = result.AddMinutes(-result.Minute);
                    result = result.AddHours(-result.Hour);
                    result = result.AddDays(1 - result.Day).AddMonths(1);
                    break;
            }

            return result;
        }
    }
}
