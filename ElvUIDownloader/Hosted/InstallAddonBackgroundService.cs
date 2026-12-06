using ElvUIDownloader.Hosted.Base;
using ElvUIDownloader.Services;
using ElvUIDownloader.Stores;
using Microsoft.Extensions.Logging;
using System.Threading;

namespace ElvUIDownloader.Hosted;

/// <summary>
/// 
/// </summary>
public class InstallAddonBackgroundService : BaseBackgroundService
{
    private readonly ProfileStore _profileStore;
    private readonly UpdateAddonService _updateAddonService;

    public InstallAddonBackgroundService(
        ILogger<InstallAddonBackgroundService> logger,
        ProfileStore profileStore,
        UpdateAddonService updateAddonService) : base(logger)
    {
        _profileStore = profileStore;
        _updateAddonService = updateAddonService;

        UseLogging = true;
        WaitingTimeAfterCompleted = TimeSpan.FromMinutes(5);
    }

    protected override async Task RunAsync(CancellationToken cancellationToken = default)
    {
        Logger.LogInformation("Выполнение запуска установки аддона");

        if (_profileStore.CurrentGroup != null)
        {
            await _updateAddonService.InstallAsync(_profileStore.CurrentGroup, cancellationToken);
        }

        await _updateAddonService.CheckAsync(cancellationToken);

        Logger.LogInformation("Установка аддона завершена");
    }
}
