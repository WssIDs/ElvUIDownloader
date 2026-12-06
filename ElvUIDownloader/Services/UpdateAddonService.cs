using ElvUIDownloader.Models;
using ElvUIDownloader.Models.Web;
using ElvUIDownloader.Stores;
using ElvUIDownloader.Utils;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;

namespace ElvUIDownloader.Services;

public class UpdateAddonService(
    ILogger<UpdateAddonService> logger,
    AddonStore addonStore,
    AppSettings appSettings,
    ProfileStore profileStore,
    ApplicationStore applicationStore,
    IHttpClientFactory clientFactory)
{
    private readonly ILogger<UpdateAddonService> _logger = logger;
    private static readonly SemaphoreSlim Semaphore = new(1, 1);

    public async Task CheckAsync(GameTypeModel gameType, CancellationToken cancellationToken = default)
    {
        var profile = profileStore.CurrentProfile;
        if (profile == null) return;

        await Semaphore.WaitAsync(cancellationToken);
        try
        {
            await GetElvUiAddonInfoAsync(cancellationToken);
            await DownloadAddonToLocalAsync(applicationStore.LocalAddonDirectory, cancellationToken);
            var status = await InspectGameTypeAsync(profile, gameType, cancellationToken);

            gameType.Mode = status.Mode;

            //ApplyStatus(elvUi, status);
            await appSettings.SaveProfileAsync(profile, cancellationToken);
        }
        catch (Exception exception)
        {
            gameType.Mode = EAddonMode.None;
            Debug.WriteLine(exception.ToString());
            throw;
        }
        finally
        {
            Semaphore.Release();
        }
    }

    public async Task CheckInfoAsync(CancellationToken cancellationToken = default)
    {
        await Semaphore.WaitAsync(cancellationToken);
        
        try
        {
            await GetElvUiAddonInfoAsync(cancellationToken);
            await DownloadAddonToLocalAsync(applicationStore.LocalAddonDirectory, cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Ошибка");
        }
        finally
        {
            Semaphore.Release();
        }
    }
    
    public async Task CheckAsync(CancellationToken cancellationToken = default)
    {
        await Semaphore.WaitAsync(cancellationToken);
        
        try
        {
            if (profileStore.CurrentGroup != null)
            {
                foreach (var profile in profileStore.CurrentGroup.SubProfiles)
                {
                    foreach (var gameType in profile.Types)
                    {
                        var status = await InspectGameTypeAsync(profile, gameType, cancellationToken);
                        gameType.Mode = status.Mode;
                    }
                }

                var temp = profileStore.CurrentProfile;
                profileStore.CurrentProfile = null;
                profileStore.CurrentProfile = temp;
                await appSettings.SaveProfileAsync(profileStore.CurrentGroup, cancellationToken);
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Ошибка");
        }
        finally
        {
            Semaphore.Release();
        }
    }

    public async Task InstallAsync(GroupModel group, CancellationToken cancellationToken = default)
    {
        var elvUi = addonStore.ElvUi;

        if (elvUi == null) return;

        await Semaphore.WaitAsync(cancellationToken);
        
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            foreach (var profile in group.SubProfiles)
            {
                foreach (var gameType in profile.Types)
                {
                    if (gameType.Mode is not (EAddonMode.NeedInstall or EAddonMode.NeedUpdate)) continue;
                    
                    addonStore.IsUpdateAddonTaskRunning = true;
                    await InstallGameTypeAsync(gameType, true, cancellationToken);
                    var status = await InspectGameTypeAsync(profile, gameType, cancellationToken);
                }
            }
        }
        finally
        {
            addonStore.IsUpdateAddonTaskRunning = false;
            addonStore.IsInstalling = false;
            addonStore.IsDownloading = false;
            Semaphore.Release();
        }
    }
    
    public async Task InstallAsync(GameTypeModel gameType, CancellationToken cancellationToken = default)
    {
        var profile = profileStore.CurrentProfile;
        var elvUi = addonStore.ElvUi;

        if (profile == null || elvUi == null) return;

        await Semaphore.WaitAsync(cancellationToken);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (gameType.Mode is EAddonMode.NeedInstall or EAddonMode.NeedUpdate)
            {
                addonStore.IsUpdateAddonTaskRunning = true;
                await InstallGameTypeAsync(gameType, true, cancellationToken);
                var status = await InspectGameTypeAsync(profile, gameType, cancellationToken);



                //ApplyStatus(addonStore.ElvUi, status);
            }
        }
        finally
        {
            addonStore.IsUpdateAddonTaskRunning = false;
            addonStore.IsInstalling = false;
            addonStore.IsDownloading = false;
            Semaphore.Release();
        }
    }

    public async Task GetElvUiAddonInfoAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Получение информации об аддоне ElvUI");

        // Если информации об аддоне нету или дата последней проверки больше 1 минуте, тогда делаем запрос иначе берем старую ссылку
        if (addonStore.ElvUi == null ||
            (addonStore.ElvUi != null && DateTime.Now - addonStore.CheckDate > TimeSpan.FromMinutes(1)))
        {
            _logger.LogInformation("Обновление информации об аддоне ElvUI требуется");

            if (addonStore.ElvUi == null)
            {
                _logger.LogInformation("В локальном хранилище не найден информация об аддоне ElvUI");
            }
            else
            {
                _logger.LogInformation("В локальном хранилище информация об аддоне ElvUI устарела");
            }

            using var client = clientFactory.CreateClient("TukuiClient");

            var res = await client.GetFromJsonAsync<ElvUiJsonModel>("addon/elvui",
                cancellationToken: cancellationToken);

            if (res != null)
            {
                addonStore.CheckDate = DateTime.Now;

                _logger.LogInformation("Информация об аддоне ElvUI успешно обновлена. Дата обновления - {UpdateDate}",
                    addonStore.CheckDate);

                addonStore.ElvUi = res;

                return;
            }

            var logText = addonStore.ElvUi != null
                ? "Информация об аддоне ElvUI будет использоваться устаревшая"
                : "Информация об аддоне не найдена на сайте.";

            _logger.LogInformation("{Message}", logText);

            return;
        }

        _logger.LogInformation("Обновление информации об аддоне ElvUI не требуется");
        _logger.LogInformation("Информация об аддоне ElvUI. Дата обновления - {UpdateDate}", addonStore.CheckDate);
    }

    private async Task<GameTypeAddonStatus> InspectGameTypeAsync(ProfileModel profile, GameTypeModel gameType, CancellationToken cancellationToken)
    {
        var elvUi = addonStore.ElvUi;

        if (elvUi == null)
        {
            gameType.Mode = EAddonMode.Error;
            return new(EAddonMode.Error, "Не удалось получить информацию об аддоне", "Обновить", string.Empty, default,
                string.Empty);
        }

        if (string.IsNullOrEmpty(gameType.PathToAddon))
        {
            gameType.Mode = EAddonMode.None;
            gameType.IsInstalled = false;
            return new(EAddonMode.None, "Не указан доступный путь к игре", "Обновить", string.Empty, default,
                string.Empty);
        }

        var addonName = elvUi.Directories.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(addonName))
        {
            return new(EAddonMode.None, "Не удалось определить папку аддона", "Обновить", string.Empty, default,
                string.Empty);
        }

        var addonDirectory = new DirectoryInfo(Path.Combine(gameType.PathToAddon, addonName));

        if (!addonDirectory.Exists)
        {
            gameType.Mode = EAddonMode.NeedInstall;
            gameType.IsInstalled = false;
            gameType.Version = null;
            gameType.Date = null;
            return new(EAddonMode.NeedInstall, "Аддон отсутствует", "Установить", string.Empty, default,
                gameType.PathToAddon);
        }

        gameType.IsInstalled = true;
        var tocFile = FindTocFile(addonDirectory);
        if (tocFile == null)
        {
            gameType.Mode = EAddonMode.None;
            gameType.Version = null;
            return new(EAddonMode.None, "Не найден файл версии аддона", "Обновить", string.Empty,
                addonDirectory.CreationTime, gameType.PathToAddon);
        }

        var versionLine = (await File.ReadAllLinesAsync(tocFile.FullName, cancellationToken))
            .FirstOrDefault(line => line.Contains("Version", StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrWhiteSpace(versionLine))
        {
            gameType.Mode = EAddonMode.None;
            gameType.Version = null;
            return new(EAddonMode.None, "Не удалось определить версию аддона", "Обновить", string.Empty,
                addonDirectory.CreationTime, gameType.PathToAddon);
        }

        var versionText = versionLine
            .Replace(" ", string.Empty)
            .Replace("#", string.Empty)
            .Replace("v", string.Empty)
            .Split(':')
            .LastOrDefault();

        if (string.IsNullOrWhiteSpace(versionText) || !Version.TryParse(versionText, out var installedVersion) ||
            !Version.TryParse(elvUi.Version, out var latestVersion))
        {
            gameType.Mode = EAddonMode.None;
            gameType.Version = null;
            return new(EAddonMode.None, "Не удалось прочитать версию аддона", "Обновить", string.Empty,
                addonDirectory.CreationTime, gameType.PathToAddon);
        }

        if (DateTime.TryParse(elvUi.LastUpdate, out var latestDate))
        {
            gameType.Date = latestDate;
        }

        gameType.Version = installedVersion.ToString();

        return installedVersion >= latestVersion
            ? new(EAddonMode.Installed, $"Текущая версия {latestVersion}",
                profile.IsForceUpdate ? "Актуально (обновить)" : "Актуально",
                $"Обновлено {gameType.Date:dd.MM.yyyy}", addonDirectory.CreationTime, gameType.PathToAddon)
            : new(EAddonMode.NeedUpdate, $"Доступна новая версия {latestVersion}", "Обновить",
                $"Обновлено {gameType.Date:dd.MM.yyyy}", addonDirectory.CreationTime, gameType.PathToAddon);
    }

    private async Task DownloadAddonToLocalAsync(string destination, CancellationToken cancellationToken = default)
    {
        var elvUi = addonStore.ElvUi;
        var addonName = elvUi?.Directories.FirstOrDefault();

        if (elvUi is null || string.IsNullOrWhiteSpace(addonName))
        {
            _logger.LogError("Не найдено ися аддона");
            
            return;
        }

        var addonPath = Path.Combine(destination, addonName);
        if (await ShouldDownloadAsync(addonPath, elvUi.Version, cancellationToken))
        {
            _logger.LogError("Загрузка аддона в локальную директорию");
            
            await DownloadAndReplace(elvUi.Url, destination, true, cancellationToken);
            
            _logger.LogInformation("Загрузка аддона произведена успешно");
        }
    }

    private async Task<bool> ShouldDownloadAsync(string addonPath, string latestVersionRaw,
        CancellationToken cancellationToken)
    {
        var addonDirectory = new DirectoryInfo(addonPath);
        if (!addonDirectory.Exists)
        {
            _logger.LogInformation("Аддон в локальной директории не найден. Необходимо скачать аддон");
            return true;
        }

        var tocFile = FindTocFile(addonDirectory);
        if (tocFile is null)
        {
            _logger.LogInformation("Toc файл не найден в локальной директории. Необходимо скачать аддон");
            return true;
        }

        var currentVersion = await ExtractVersionFromTocAsync(tocFile.FullName, cancellationToken);
        if (currentVersion is null)
        {
            _logger.LogInformation("Версия аддона не определена в локальной директории. Необходимо скачать аддон");
            return true;
        }

        // Если на сервере версия невалидна, не перезаписываем рабочий локальный аддон
        if (!Version.TryParse(latestVersionRaw.TrimStart('v', 'V', ' '), out var latestVersion))
        {
            _logger.LogError("Версия аддона на сервере невалидна");
            return false;
        }

        var needDownload = currentVersion < latestVersion;

        if (needDownload)
        {
            _logger.LogInformation("Текущая скачанная версия аддона [{CurrentVersion}]. Версия на сервере [{LatestVersion}]. Требуется обновление локальной версии аддона", currentVersion, latestVersion);
        }
        else
        {
            _logger.LogInformation("Текущая скачанная версия аддона [{CurrentVersion}]. Версия на сервере [{LatestVersion}]. Обновление локальной версии аддона не требуется", currentVersion, latestVersion);
        }
        
        // Скачиваем только если локальная версия строго меньше актуальной
        return needDownload;
    }

    private async Task<Version?> ExtractVersionFromTocAsync(string tocFilePath, CancellationToken cancellationToken)
    {
        // File. ReadLinesAsync читает файл лениво и останавливается, как только найдёт нужную строку
        await foreach (var line in File.ReadLinesAsync(tocFilePath, cancellationToken))
        {
            if (!line.StartsWith("## Version:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var rawVersion = line.AsSpan("## Version:".Length).Trim().TrimStart("vV ");
            return Version.TryParse(rawVersion, out var version) ? version : null;
        }

        return null;
    }

    private static FileInfo? FindTocFile(DirectoryInfo addonDirectory)
    {
        const string name = "ElvUI";
        const string extension = "toc";
        var paths = new[]
        {
            Path.Combine(addonDirectory.FullName, $"{name}_Classic.{extension}"),
            Path.Combine(addonDirectory.FullName, $"{name}_Cata.{extension}"),
            Path.Combine(addonDirectory.FullName, $"{name}.{extension}"),
            Path.Combine(addonDirectory.FullName, $"{name}_Vanilla.{extension}")
        };

        return paths.Select(path => new FileInfo(path)).FirstOrDefault(file => file.Exists);
    }

    // private static string? GetAddonPath(ProfileModel profile)
    // {
    //     if (string.IsNullOrWhiteSpace(profile.InstallLocation) || !Directory.Exists(profile.InstallLocation))
    //     {
    //         return null;
    //     }
    //
    //     var gameFolder = profile.Type switch
    //     {
    //         EGameType.Retail => "_retail_",
    //         EGameType.Classic => "_classic_",
    //         EGameType.Forever => "_forever_",
    //         _ => throw new ArgumentOutOfRangeException(nameof(profile.Type), profile.Type, null)
    //     };
    //
    //     return Path.Combine(profile.InstallLocation, gameFolder, "Interface", "AddOns");
    // }

    //private string GetAddonPath(ProfileModel? profile, GameTypeModel gameType)
    //{
    //    if (profile == null) return string.Empty;

    //    if (string.IsNullOrWhiteSpace(profile.InstallLocation) || !Directory.Exists(profile.InstallLocation))
    //    {
    //        return string.Empty;
    //    }

    //    var gameFolder = gameType.Type switch
    //    {
    //        EGameType.Retail => "_retail_",
    //        EGameType.Classic => "_classic_",
    //        EGameType.Forever => "_forever_",
    //        _ => throw new ArgumentOutOfRangeException(nameof(gameType.Type), gameType.Type, null)
    //    };

    //    return Path.Combine(profile.InstallLocation, gameFolder, "Interface", "AddOns");
    //}

    private async Task InstallGameTypeAsync(
        GameTypeModel gameType,
        bool updateVisibleProgress,
        CancellationToken cancellationToken)
    {
        var profile = profileStore.CurrentProfile;
        var elvUi = addonStore.ElvUi;

        if (profile == null) return;
        if (elvUi == null) return;

        if (updateVisibleProgress)
        {
            addonStore.IsUpdateAddonTaskRunning = true;
        }

        try
        {
            await CopyAndReplace(applicationStore.LocalAddonDirectory, gameType.PathToAddon, updateVisibleProgress, cancellationToken);

            gameType.IsInstalled = true;
            gameType.Version = elvUi.Version;
            gameType.Date = DateTime.Now;
            gameType.Mode = EAddonMode.Installed;

            // profile.Date = DateTime.Now;
            // profile.Version = elvUi.Version;
            // profile.IsInstalled = true;
            await appSettings.SaveProfileAsync(profile, cancellationToken);
        }
        finally
        {
            if (updateVisibleProgress)
            {
                addonStore.IsUpdateAddonTaskRunning = false;
                addonStore.IsInstalling = false;
                addonStore.IsDownloading = false;
            }
        }
    }

        private async Task CopyAndReplace(
        string sourcePath,
        string destinationPath,
        bool updateVisibleProgress,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(destinationPath);

        if (updateVisibleProgress)
        {
            addonStore.IsInstalling = true;
            addonStore.IsDownloading = true;
        }

        if (!Directory.Exists(sourcePath))
        {
            throw new InvalidOperationException($"Локальная директория аддона не найдена {sourcePath}");
        }
        
        if (updateVisibleProgress)
        {
            addonStore.IsInstalling = true;
        }

        try
        {
            foreach (var localDirectory in Directory.GetDirectories(sourcePath))
            {
                var addonName = Path.GetFileName(localDirectory);
                var destinationDirectory = new DirectoryInfo(Path.Combine(destinationPath, addonName));

                if (destinationDirectory.Exists)
                {
                    destinationDirectory.Delete(true);
                }

                await DirectoryInfoEx.CopyFilesRecursivelyAsync(localDirectory, destinationDirectory.FullName);
            }
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Ошибка");
        }
    }
    
    private async Task DownloadAndReplace(
        string downloadUrl,
        string destinationPath,
        bool updateVisibleProgress,
        CancellationToken cancellationToken)
    {
        using var downloadClient = clientFactory.CreateClient("TukuiClient");
        Directory.CreateDirectory(destinationPath);

        if (updateVisibleProgress)
        {
            addonStore.IsInstalling = true;
            addonStore.IsDownloading = true;
        }

        using var responseMessage = await downloadClient.GetAsync(downloadUrl, cancellationToken);
        responseMessage.EnsureSuccessStatusCode();
        var fileName = responseMessage.Content.Headers.ContentDisposition?.FileName;

        if (fileName == null)
        {
            throw new InvalidOperationException("Сервер не вернул архив аддона.");
        }

        if (updateVisibleProgress)
        {
            addonStore.IsInstalling = false;
        }

        await using var stream = new MemoryStream();
        IProgress<float>? progress = updateVisibleProgress
            ? new Progress<float>(value => addonStore.Progress = value)
            : null;
        await downloadClient.DownloadAsync(downloadUrl, stream, progress, cancellationToken);

        if (updateVisibleProgress)
        {
            addonStore.IsInstalling = true;
        }

        stream.Position = 0;
        await using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        var extractionPath = Path.Combine(Path.GetTempPath(), "ElvUIDownloader", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(extractionPath);

        try
        {
            await archive.ExtractToDirectoryAsync(extractionPath, cancellationToken);

            foreach (var localDirectory in Directory.GetDirectories(extractionPath))
            {
                var addonName = Path.GetFileName(localDirectory);
                var destinationDirectory = new DirectoryInfo(Path.Combine(destinationPath, addonName));

                if (destinationDirectory.Exists)
                {
                    destinationDirectory.Delete(true);
                }

                await DirectoryInfoEx.CopyFilesRecursivelyAsync(localDirectory, destinationDirectory.FullName);
            }
        }
        finally
        {
            if (Directory.Exists(extractionPath))
            {
                Directory.Delete(extractionPath, true);
            }
        }
    }

    private sealed record GameTypeAddonStatus(
        EAddonMode Mode,
        string TextVersionInfo,
        string UpdateText,
        string UpdateToolTipText,
        DateTime InstallTime,
        string PathToAddon);
}
