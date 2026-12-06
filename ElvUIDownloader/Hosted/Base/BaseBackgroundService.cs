using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Threading;

namespace ElvUIDownloader.Hosted.Base;

public abstract class BaseBackgroundService : BackgroundService
{
    protected bool StartAfterRun { get; set; } = false;

    private bool _isFirstRun = true;

    public string TaskName { get; set; }

    public bool UseLogging { get; set; }

    protected ILogger<BaseBackgroundService> Logger { get; }

    public TimeSpan WaitingTimeAfterCompleted = TimeSpan.FromMilliseconds(250);

    public BaseBackgroundService(ILogger<BaseBackgroundService> logger)
    {
        Logger = logger;

        TaskName = $"{GetType().Name}";
    }

    protected override async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                if (!StartAfterRun)
                {
                    if (_isFirstRun)
                    {
                        _isFirstRun = false;

                        if (UseLogging)
                        {
                            Logger.LogInformation("[{TaskName}] Пропускаем запуск после старта", TaskName);
                        }
                    }
                    else
                    {
                        if (UseLogging)
                        {
                            Logger.LogInformation("[{TaskName}] Запуск: [{Time}]", TaskName, DateTimeOffset.Now);
                        }

                        await RunAsync(cancellationToken);
                    }
                }
                else
                {
                    if (UseLogging)
                    {
                        Logger.LogInformation("[{TaskName}] Запуск: [{Time}]", TaskName, DateTimeOffset.Now);
                    }

                    await RunAsync(cancellationToken);
                }

                if (UseLogging)
                {
                    Logger.LogInformation("[{TaskName}] Задача выполнена успешно: [{Time}]. Следующий запуск через: [{NextTime}]", TaskName, DateTimeOffset.Now, WaitingTimeAfterCompleted);
                }

                await Task.Delay(WaitingTimeAfterCompleted, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "[{TaskName}] Фоновая задача завершилась с ошибкой", TaskName);
                Logger.LogInformation("[{TaskName}] Задача завершилась с ошибкой: [{Time}]", TaskName, DateTimeOffset.Now);

                try
                {
                    await Task.Delay(WaitingTimeAfterCompleted, cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }

    protected abstract Task RunAsync(CancellationToken cancellationToken = default);
}