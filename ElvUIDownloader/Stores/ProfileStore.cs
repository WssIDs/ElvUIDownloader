using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using ElvUIDownloader.Models;
using ElvUIDownloader.Models.Messages;

namespace ElvUIDownloader.Stores;

public partial class ProfileStore(AppSettings appSettings) : ObservableObject
{
    [ObservableProperty]
    public partial GroupModel? CurrentGroup { get; set; }
    
    /// <summary>
    /// 
    /// </summary>
    [ObservableProperty]
    public partial ProfileModel? CurrentProfile { get; set; }

    partial void OnCurrentProfileChanged(ProfileModel? value)
    {
        WeakReferenceMessenger.Default.Send(new ProfileChangedMessage(value));
    }
    
    partial void OnCurrentGroupChanged(GroupModel? value)
    {
        appSettings.CurrentProfile = value?.Name ?? string.Empty;
        CurrentProfile = value?.SubProfiles.FirstOrDefault();
    }
}
