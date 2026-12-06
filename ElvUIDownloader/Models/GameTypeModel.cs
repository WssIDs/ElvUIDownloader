using CommunityToolkit.Mvvm.ComponentModel;
using ElvUIDownloader.Models.Enums;
using ElvUIDownloader.Stores;

namespace ElvUIDownloader.Models;

/// <summary>
/// 
/// </summary>
public partial class GameTypeModel : ObservableObject
{
    [ObservableProperty]
    public partial EGameType Type { get; set; }
    
    /// <summary>
    /// 
    /// </summary>
    [ObservableProperty]
    public partial bool IsInstalled { get; set; }
    
    /// <summary>
    /// 
    /// </summary>
    [ObservableProperty]
    public partial DateTime? Date { get; set; }

    /// <summary>
    /// 
    /// </summary>
    [ObservableProperty]
    public partial string? Version { get; set; }
    
    [ObservableProperty]
    public partial EAddonMode Mode { get; set; } = EAddonMode.None;
    
    [ObservableProperty]
    public partial string PathToAddon { get; set; } = string.Empty;
}