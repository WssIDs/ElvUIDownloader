using System.Collections.ObjectModel;
using System.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ElvUIDownloader.Models;
using ElvUIDownloader.Models.Enums;

namespace ElvUIDownloader.ViewModels;

/// <summary>
/// 
/// </summary>
public partial class GameTypeProfileModel : ObservableObject
{
    [ObservableProperty]
    public required partial EGameType Type { get; set; }
    
    [ObservableProperty]
    public partial bool IsChecked { get; set; }
}

/// <summary>
/// 
/// </summary>
public partial class AddProfileViewModel : ViewModelBase
{
    public AddProfileViewModel()
    {
        Title = "Новый профиль";
        OkButton = "Добавить";

        Types =
        [
            new GameTypeProfileModel
            {
                Type = EGameType.Retail,
                IsChecked = false
            },
            new GameTypeProfileModel
            {
                Type = EGameType.Classic,
                IsChecked = false
            },
            new GameTypeProfileModel
            { 
                Type = EGameType.Forever,
                IsChecked = false
            }
        ];

        Profile = new ProfileModel();
    }

    [ObservableProperty]
    public partial ProfileModel Profile { get; set; }

    [ObservableProperty]
    public partial bool IsManualSelectDirectory { get; set; }

    [ObservableProperty]
    public partial ObservableCollection<GameTypeProfileModel> Types { get; set; }

    [ObservableProperty]
    public partial List<string> InstalledWows { get; set; } = [];

    [ObservableProperty]
    public partial string? SelectedInstalledWow { get; set; }

    [ObservableProperty]
    public partial string ValidationMessage { get; set; } = string.Empty;

    public List<string> ExistingNames { get; set; } = [];

    partial void OnSelectedInstalledWowChanged(string? value)
    {
        if (!IsManualSelectDirectory)
        {
            Profile.InstallLocation = SelectedInstalledWow;
        }
    }

    [ObservableProperty]
    public partial string OkButton { get; set; }

    [ObservableProperty]
    public partial string Title { get; set; }

    [RelayCommand] 
    private Task SelectFolderAsync(CancellationToken cancellationToken = default)
    {
        var res = DialogService.OpenFolderDialog();

        if (res.Result)
        {
            Profile.InstallLocation = res.SelectedDirectory;
        }

        return Task.CompletedTask;
    }


    [RelayCommand]
    private Task SaveProfileAsync(CancellationToken cancellationToken = default)
    {
        var name = Profile.Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            ValidationMessage = "Введите название подпрофиля.";
            return Task.CompletedTask;
        }

        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            ValidationMessage = "В названии есть недопустимые символы.";
            return Task.CompletedTask;
        }

        if (ExistingNames.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            ValidationMessage = "Подпрофиль с таким названием уже существует в этой группе.";
            return Task.CompletedTask;
        }

        Profile.Name = name;
        DialogResult = true;
        return Task.CompletedTask;
    }
}
