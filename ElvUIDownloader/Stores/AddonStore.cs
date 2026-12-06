using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ElvUIDownloader.Models;
using ElvUIDownloader.Models.Web;

namespace ElvUIDownloader.Stores;

public enum EAddonMode
{
    [Description("Нет данных")]
    None,
    [Description("Требуется установка")]
    NeedInstall,
    [Description("Требуется обновление")]
    NeedUpdate,
    [Description("Установлено")]
    Installed,
    [Description("Ошибка")]
    Error
}

/// <summary>
/// 
/// </summary>
public partial class AddonStore : ObservableObject
{
    /// <summary>
    /// Дата проверки аддона, если проверка проводилась больше 2 часов назад
    /// </summary>
    [ObservableProperty]
    public partial DateTime CheckDate { get; set; } = default;
        
    /// <summary>
    /// 
    /// </summary>
    [ObservableProperty]
    public partial TimerModel ElapsedTime { get; set; } = new(TimeSpan.FromSeconds(30));

    /// <summary>
    /// 
    /// </summary>
    [ObservableProperty]
    public partial ElvUiJsonModel? ElvUi { get; set; }

    [ObservableProperty]
    public partial float Progress { get; set; }

    [ObservableProperty]
    public partial bool IsDownloading { get; set; }

    [ObservableProperty]
    public partial bool IsInstalling { get; set; }

    [ObservableProperty]
    public partial bool IsUpdateAddonTaskRunning { get; set; }
}