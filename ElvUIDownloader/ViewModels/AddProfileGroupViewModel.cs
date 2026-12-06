using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Threading;
using ElvUIDownloader.DI;

namespace ElvUIDownloader.ViewModels;

public partial class AddProfileGroupViewModel(DialogService dialogService) : ViewModelBase
{
    [ObservableProperty]
    public partial string ImagePath { get; set; } = string.Empty;
    
    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;
    
    [ObservableProperty]
    public partial string Description { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Title { get; set; } = "Новая группа профилей";

    [ObservableProperty]
    public partial string OkButton { get; set; } = "Создать";

    [ObservableProperty]
    public partial string ValidationMessage { get; set; } = string.Empty;

    public List<string> ExistingNames { get; set; } = [];

    [RelayCommand]
    private Task SelectImageAsync(CancellationToken cancellationToken = default)
    {
        var result = dialogService.OpenFileDialog();

        if (!result.Result) return Task.CompletedTask;
        
        if (!string.IsNullOrEmpty(result.SelectedFileName))
        {
            ImagePath = result.SelectedFileName;
        }

        return Task.CompletedTask;
    }
    
    [RelayCommand]
    private Task SaveGroupAsync(CancellationToken cancellationToken = default)
    {
        var name = Name.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            ValidationMessage = "Введите название группы.";
            return Task.CompletedTask;
        }

        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            ValidationMessage = "В названии есть недопустимые символы.";
            return Task.CompletedTask;
        }

        if (ExistingNames.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            ValidationMessage = "Группа с таким названием уже существует.";
            return Task.CompletedTask;
        }

        Name = name;
        Description = Description.Trim();
        DialogResult = true;
        return Task.CompletedTask;
    }
}
