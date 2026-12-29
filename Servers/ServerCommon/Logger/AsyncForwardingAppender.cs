using log4net.Appender;
using log4net.Core;
using log4net.Util;
using System.Threading.Channels;

namespace ServerCommon.Log;

// ForwardingAppender 기본형 상속용
public abstract class ForwardingAppenderData : AppenderSkeleton, IAppenderAttachable
{
    private AppenderAttachedImpl? _appenderAttached;

    public void AddAppender(IAppender appender) =>
        (_appenderAttached ??= new AppenderAttachedImpl()).AddAppender(appender);

    public AppenderCollection Appenders =>
        _appenderAttached?.Appenders ?? AppenderCollection.EmptyCollection;

    public IAppender? GetAppender(string name) => _appenderAttached?.GetAppender(name);
    public void RemoveAllAppenders() => _appenderAttached?.RemoveAllAppenders();
    public IAppender? RemoveAppender(IAppender appender) => _appenderAttached?.RemoveAppender(appender);
    public IAppender? RemoveAppender(string name) => _appenderAttached?.RemoveAppender(name);
}

public class AsyncForwardingAppender : ForwardingAppenderData
{
    private readonly Channel<LoggingEvent> _channel = Channel.CreateUnbounded<LoggingEvent>(
        new UnboundedChannelOptions { SingleReader = true });
    private readonly Task _workerTask;
    private readonly CancellationTokenSource _cts = new();

    public AsyncForwardingAppender()
    {
        // 백그라운드 전용 단일 Task에서 파일 Write 수행 (게임 로직 스레드 블로킹 방지)
        _workerTask = Task.Run(ProcessQueueAsync);
    }

    protected override void Append(LoggingEvent loggingEvent)
    {
        // 백그라운드 스레드로 넘어가기 전 스레드ID/스택 등 불변 데이터 고정
        loggingEvent.Fix = FixFlags.Partial;
        _channel.Writer.TryWrite(loggingEvent);
    }

    private async Task ProcessQueueAsync()
    {
        var reader = _channel.Reader;
        while (await reader.WaitToReadAsync(_cts.Token).ConfigureAwait(false))
        {
            while (reader.TryRead(out var logEvent))
            {
                // 실제 자식 Appender(RollingFileAppender)로 디스크 출력
                foreach (var appender in Appenders)
                {
                    appender.DoAppend(logEvent);
                }
            }
        }
    }

    protected override void OnClose()
    {
        _channel.Writer.Complete();
        _cts.Cancel();
        _workerTask.Wait(TimeSpan.FromSeconds(3)); // 잔여 로그 Flush 대기
        base.OnClose();
    }
}
