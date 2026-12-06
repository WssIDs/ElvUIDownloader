using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ElvUIDownloader.Models;

/// <summary>
/// A named group of game installation profiles.
/// </summary>
public partial class GroupModel : ObservableObject
{
    [ObservableProperty]
    public partial string ImagePath { get; set; } = string.Empty;
    
    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;
    
    [ObservableProperty]
    public partial string Description { get; set; } = string.Empty;

    [ObservableProperty]
    public partial ObservableCollection<ProfileModel> SubProfiles { get; set; } = [];
}
