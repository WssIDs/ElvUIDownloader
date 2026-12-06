using CommunityToolkit.Mvvm.ComponentModel;
using ElvUIDownloader.Models.Enums;
using ElvUIDownloader.Stores;
using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace ElvUIDownloader.Models;


/// <summary>
/// Профиль
/// </summary>
public partial class ProfileModel : ObservableObject
{
    [ObservableProperty]
    public partial bool IsActive { get; set; } = true;

    /// <summary>
    /// 
    /// </summary>
    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    /// <summary>
    /// 
    /// </summary>
    [ObservableProperty]
    public partial string? InstallLocation { get; set; }
    
    /// <summary>
    /// Тип игры
    /// </summary>
    [ObservableProperty]
    public partial ObservableCollection<GameTypeModel> Types { get; set; } = [];
    
    /// <summary>
    /// 
    /// </summary>
    [ObservableProperty]
    public partial bool IsForceInstall { get; set; }

    /// <summary>
    /// 
    /// </summary>
    [ObservableProperty]
    public partial bool IsForceUpdate { get; set; }


    public string GetAddonPath(GameTypeModel gameType)
    {
        if (string.IsNullOrWhiteSpace(InstallLocation) || !Directory.Exists(InstallLocation))
        {
            return string.Empty;
        }

        var gameFolder = gameType.Type switch
        {
            EGameType.Retail => "_retail_",
            EGameType.Classic => "_classic_",
            EGameType.Forever => "_forever_",
            _ => throw new ArgumentOutOfRangeException(nameof(gameType.Type), gameType.Type, null)
        };

        return Path.Combine(InstallLocation, gameFolder, "Interface", "AddOns");
    }
}