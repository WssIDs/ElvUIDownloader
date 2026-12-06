using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ElvUIDownloader.Models;
using ElvUIDownloader.Services;
using ElvUIDownloader.Stores;
using ElvUIDownloader.Utils;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.Messaging;
using ElvUIDownloader.Models.Messages;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;

namespace ElvUIDownloader.ViewModels;

public partial class MainViewModel : ViewModelBase, IRecipient<ProfileChangedMessage>
{
    public MainViewModel()
    {
        
    }
    
    private readonly RegistryService _registryService;
    public UpdateAddonService UpdateAddonService { get; }
    public UpdateApplicationService UpdateApplicationService { get; }
    
    /// <summary>
    /// 
    /// </summary>
    /// <param name="appSettings"></param>
    /// <param name="registryService"></param>
    /// <param name="profileStore"></param>
    /// <param name="addonStore"></param>
    /// <param name="applicationStore"></param>
    /// <param name="updateAddonService"></param>
    /// <param name="updateApplicationService"></param>
    public MainViewModel(AppSettings appSettings, RegistryService registryService,
        ProfileStore profileStore,
        AddonStore addonStore,
        ApplicationStore applicationStore,
        UpdateAddonService updateAddonService,
        UpdateApplicationService updateApplicationService)
    {
        ProfileStore = profileStore;
        AddonStore = addonStore;
        ApplicationStore = applicationStore;

        UpdateApplicationService = updateApplicationService;
        UpdateAddonService = updateAddonService;
        _registryService = registryService;

        UpdateToolTipText = "Обновить";
        UpdateText = "Обновить";

        AppSettings = appSettings;
        var defaultProfile = AppSettings.Profiles.FirstOrDefault(profile => profile.Name == AppSettings.CurrentProfile)
                             ?? AppSettings.Profiles.FirstOrDefault();
        ProfileStore.CurrentGroup = defaultProfile;

        IsSelectedProfile = true; // = ProfileStore.CurrentProfile != null;

        Title = $"Профиль - {defaultProfile?.Name ?? "Нет профиля"} - {ApplicationStore.Version}";

        if (AppSettings.StartMinimize)
        {
            IsVisible = false;
            AddonStore.ElapsedTime.Start();
            ApplicationStore.ElapsedTime.Start();
            
            return;
        }
        
        DialogService.UnHide<MainViewModel>();
        IsVisible = true;
        
        WeakReferenceMessenger.Default.Register(this);
    }
    
    [ObservableProperty]
    public partial ProfileStore ProfileStore { get; set; }
    
    [ObservableProperty]
    public partial AddonStore AddonStore { get; set; }
    
    [ObservableProperty]
    public partial ApplicationStore ApplicationStore { get; set; }

    [ObservableProperty]
    public partial bool IsVisible { get; set; }

    [ObservableProperty]
    public partial AppSettings AppSettings { get; set; }

    partial void OnAppSettingsChanged(AppSettings value)
    {
        OnPropertyChanged(nameof(InstallAddonCommand));
        OnPropertyChanged(nameof(CheckAddonCommand));
        OnPropertyChanged(nameof(DeleteAddonCommand));
        //OnPropertyChanged(nameof(UpdateCommand));
        //OnPropertyChanged(nameof(DeleteCommand));
    }

    [ObservableProperty]
    public partial bool IsSelectedProfile { get; set; }

    /// <summary>
    /// 
    /// </summary>
    [ObservableProperty]
    public partial string UpdateToolTipText { get; set; }

    /// <summary>
    /// 
    /// </summary>
    [ObservableProperty]
    public partial string UpdateText { get; set; }

    [ObservableProperty]
    public partial string Title { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CheckAddonCommand))]
    [NotifyCanExecuteChangedFor(nameof(InstallAddonCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteAddonCommand))]
    public partial bool IsBusy { get; set; }
    
    /// <summary>
    /// 
    /// </summary>
    /// <exception cref="Exception"></exception>
    [RelayCommand(CanExecute = nameof(CanCheckUpdateApplication))]
    private async Task CheckUpdateApplicationAsync(CancellationToken cancellationToken = default)
    {
        IsBusy = true;

        await UpdateApplicationService.CheckAsync(cancellationToken);

        var notificationBuilder = new AppNotificationBuilder()
               .AddText("Обновление приложения")
               .AddArgument("update_action", "check_update");

        if (ApplicationStore.IsNeedUpdate)
        {
            notificationBuilder
                .AddText("Обновление загружено. Обновить?")

                .AddButton(new AppNotificationButton("Да")
                    .AddArgument("update_action", "confirm_update"))
                .AddButton(new AppNotificationButton("Отмена")
                    .AddArgument("action", "dismiss"));
        }
        else
        {
            notificationBuilder
                .AddText("Обновление не требуется");
        }

        TryShowNotification(notificationBuilder.BuildNotification());

        IsBusy = false;
    }

    private bool CanCheckUpdateApplication()
    {
        return (!IsBusy || IsSelectedProfile) && ProfileStore.CurrentProfile != null;
    }

    /// <summary>
    /// 
    /// </summary>
    /// <exception cref="Exception"></exception>
    [RelayCommand(CanExecute = nameof(CanReInstallApplication))]
    private async Task ReInstallApplicationAsync(CancellationToken cancellationToken = default)
    {
        IsBusy = true;

        var notificationBuilder = new AppNotificationBuilder()
       .AddText("Переустановка приложения")
       .AddArgument("update_action", "check_update")
            .AddText("Переустановить приложение?")

            .AddButton(new AppNotificationButton("Да")
                .AddArgument("update_action", "confirm_update"))
            .AddButton(new AppNotificationButton("Отмена")
                .AddArgument("action", "dismiss"));

        TryShowNotification(notificationBuilder.BuildNotification());

        IsBusy = false;
    }

    private bool CanReInstallApplication()
    {
        ApplicationStore.LocalSetupFilename.Refresh();

        return !IsBusy || IsSelectedProfile || ProfileStore.CurrentProfile != null || ApplicationStore.LocalSetupFilename.Exists;
    }

    private static void TryShowNotification(AppNotification notification)
    {
        try
        {
            AppNotificationManager.Default.Show(notification);
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"Не удалось показать уведомление: {exception}");
        }
    }

    /// <summary>
    /// 
    /// </summary>
    /// <exception cref="Exception"></exception>
    [RelayCommand(CanExecute = nameof(CanInstallAddon))]
    private async Task InstallAddonAsync(GameTypeModel? gameType, CancellationToken cancellationToken = default)
    {
        try
        {
            if (gameType == null) return;
            
            IsBusy = true;
            
            await UpdateAddonService.CheckAsync(gameType, cancellationToken);
            await UpdateAddonService.InstallAsync(gameType, cancellationToken);
            await UpdateAddonService.CheckAsync(gameType, cancellationToken);

            InstallAddonCommand.NotifyCanExecuteChanged();
            InstallAddonInProfileCommand.NotifyCanExecuteChanged();
            DeleteAddonInProfileCommand.NotifyCanExecuteChanged();
            
            IsBusy = false;
        }
        catch (Exception)
        {
            IsBusy = false;
        }
    }

    private bool CanInstallAddon(GameTypeModel? gameType)
    {
        var res = !IsBusy && AddonStore.ElvUi is not null && gameType is { Mode: EAddonMode.NeedInstall or EAddonMode.NeedUpdate };

        Debug.WriteLine($"Can Install - {ProfileStore.CurrentProfile?.Name} - {res}");

        return res;
    }

    [RelayCommand(CanExecute = nameof(CanCheckAddon))]
    private async Task CheckAddonAsync(GameTypeModel? gameType, CancellationToken cancellationToken = default)
    {
        if (IsBusy || ProfileStore.CurrentProfile == null) return;


        if (gameType == null) return;

        if (!gameType.PathToAddon.StartsWith(ProfileStore.CurrentProfile.InstallLocation!))
        {
            ProfileStore.CurrentProfile = ProfileStore.CurrentGroup!.SubProfiles.FirstOrDefault(x => gameType.PathToAddon.StartsWith(x.InstallLocation!));
        }


        try
        {
            IsBusy = true;

            if (gameType != null)
            {
                await UpdateAddonService.CheckAsync(gameType, cancellationToken);
            }
            
            InstallAddonCommand.NotifyCanExecuteChanged();
            InstallAddonInProfileCommand.NotifyCanExecuteChanged();
            DeleteAddonInProfileCommand.NotifyCanExecuteChanged();
        }
        catch(OperationCanceledException e)
        {
            ///
            Debug.WriteLine("{e}", e);
        }
        catch(Exception ex)
        {
            IsBusy = false;
            MessageBox.Show($"Произошла ошибка {ProfileStore.CurrentProfile.Name} : {gameType?.Type} - {ex.Message}", "Ошибка");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanCheckAddon(GameTypeModel? gameType)
    {
        return !IsBusy && gameType != null;
    }

    // /// <summary>
    // /// 
    // /// </summary>
    // /// <exception cref="Exception"></exception>
    // [RelayCommand(CanExecute = nameof(CanInstallForce))]
    // private async Task InstallForceAsync(CancellationToken cancellationToken = default)
    // {
    //     try
    //     {
    //         IsBusy = true;
    //
    //         await DeleteCommand.ExecuteAsync(null);
    //         await UpdateAddonService.CheckAsync(cancellationToken);
    //         await UpdateAddonService.InstallAsync(cancellationToken);
    //         await UpdateAddonService.CheckAsync(cancellationToken);
    //
    //         IsBusy = false;
    //     }
    //     catch (Exception)
    //     {
    //         IsBusy = false;
    //     }
    // }
    //
    // private bool CanInstallForce()
    // {
    //     if (IsBusy) return false;
    //     return ProfileStore.CurrentProfile is { IsForceInstall: true, IsInstalled: true };
    // }

    // /// <summary>
    // /// 
    // /// </summary>
    // /// <exception cref="Exception"></exception>
    // [RelayCommand(CanExecute = nameof(CanUpdateProfile))]
    // private async Task UpdateAsync(CancellationToken cancellationToken = default)
    // {
    //     try
    //     {
    //         IsBusy = true;
    //
    //         await UpdateAddonService.CheckAsync(cancellationToken);
    //         await UpdateAddonService.InstallAsync(cancellationToken);
    //         await UpdateAddonService.CheckAsync(cancellationToken);
    //
    //         IsBusy = false;
    //     }
    //     catch (Exception)
    //     {
    //         IsBusy = false;
    //     }
    // }

    // private bool CanUpdateProfile()
    // {
    //     if (IsBusy) return false;
    //
    //     if (AddonStore.Mode != EAddonMode.NeedUpdate)
    //     {
    //         if (ProfileStore.CurrentProfile is { IsInstalled: true, IsForceUpdate: true })
    //         {
    //             return true;
    //         }
    //
    //         if (ProfileStore.CurrentProfile is { IsInstalled: true, IsForceUpdate: false })
    //         {
    //             return false;
    //         }
    //
    //         if (ProfileStore.CurrentProfile is { IsInstalled: false, IsForceUpdate: true })
    //         {
    //             return false;
    //         }
    //     }
    //
    //     return ProfileStore.CurrentProfile is { IsForceUpdate: true } || AddonStore.Mode == EAddonMode.NeedUpdate;
    // }


    /// <summary>
    /// 
    /// </summary>
    /// <exception cref="Exception"></exception>
    [RelayCommand(CanExecute = nameof(CanDeleteAddon))]
    private async Task DeleteAddonAsync(GameTypeModel? gameType, CancellationToken cancellationToken = default)
    {
        try
        {
            IsBusy = true;
    
            if(gameType == null) return;
            
            if (AddonStore.ElvUi != null)
            {
                foreach (var dir in AddonStore.ElvUi.Directories
                             .Select(elvUiDirectory => Path.Combine(gameType.PathToAddon, elvUiDirectory))
                             .Where(Directory.Exists))
                {
                    Directory.Delete(dir, true);
                }
    
                if (ProfileStore.CurrentProfile != null)
                {
                    gameType.Date = null;
                    gameType.Version = null;
                    gameType.IsInstalled = false;
                    gameType.Mode = EAddonMode.None;
                    
                    await AppSettings.SaveProfileAsync(ProfileStore.CurrentProfile, cancellationToken);
                }
    
                await UpdateAddonService.CheckAsync(gameType, cancellationToken);
            }
            
            InstallAddonCommand.NotifyCanExecuteChanged();
            InstallAddonInProfileCommand.NotifyCanExecuteChanged();
            DeleteAddonInProfileCommand.NotifyCanExecuteChanged();
            
            IsBusy = false;
        }
        catch (Exception)
        {
            IsBusy = false;
        }
    }

    private bool CanDeleteAddon(GameTypeModel? gameType)
    {
         return !IsBusy && AddonStore is { ElvUi: not null } && gameType is { Mode: EAddonMode.Installed or EAddonMode.NeedUpdate };
    }
    
    [RelayCommand(CanExecute = nameof(CanInstallAddonInProfile))]
    private async Task InstallAddonInProfileAsync(ProfileModel? profile, CancellationToken cancellationToken = default)
    {
        if (IsBusy || profile == null) return;

        try
        {
            IsBusy = true;

            foreach (var gameType in profile.Types)
            {
                await UpdateAddonService.InstallAsync(gameType, cancellationToken);
            }
            
            InstallAddonInProfileCommand.NotifyCanExecuteChanged();
            DeleteAddonInProfileCommand.NotifyCanExecuteChanged();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanInstallAddonInProfile(ProfileModel? profile)
    {
        if(profile == null) return false;
        
        return profile.Types.Any(x => x.Mode is EAddonMode.NeedUpdate or EAddonMode.NeedInstall);
    }
    
    [RelayCommand(CanExecute = nameof(CanCheckAddonInProfile))]
    private async Task CheckAddonInProfileAsync(CancellationToken cancellationToken = default)
    {
        if (IsBusy || ProfileStore.CurrentProfile == null) return;

        try
        {
            IsBusy = true;

            foreach (var gameType in ProfileStore.CurrentProfile.Types)
            {
                await UpdateAddonService.CheckAsync(gameType, cancellationToken);
            }
            
            InstallAddonInProfileCommand.NotifyCanExecuteChanged();
            DeleteAddonInProfileCommand.NotifyCanExecuteChanged();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanCheckAddonInProfile()
    {
        return !IsBusy;
    }
    
    /// <summary>
    /// 
    /// </summary>
    /// <exception cref="Exception"></exception>
    [RelayCommand(CanExecute = nameof(CanDeleteAddonInProfile))]
    private async Task DeleteAddonInProfileAsync(ProfileModel? profile, CancellationToken cancellationToken = default)
    {
        try
        {
            if(profile == null) return;
            
            IsBusy = true;
            
            if (AddonStore.ElvUi != null)
            {
                foreach (var gameType in profile.Types)
                {
                    foreach (var dir in AddonStore.ElvUi.Directories
                                 .Select(elvUiDirectory => Path.Combine(gameType.PathToAddon, elvUiDirectory))
                                 .Where(Directory.Exists))
                    {
                        Directory.Delete(dir, true);
                    }

                    if (ProfileStore.CurrentProfile != null)
                    {
                        gameType.Date = null;
                        gameType.Version = null;
                        gameType.IsInstalled = false;
                        gameType.Mode = EAddonMode.None;
                    }

                    await UpdateAddonService.CheckAsync(gameType, cancellationToken);

                }                     
                
                await AppSettings.SaveProfileAsync(profile, cancellationToken);
            }
    
            InstallAddonInProfileCommand.NotifyCanExecuteChanged();
            
            IsBusy = false;
        }
        catch (Exception)
        {
            IsBusy = false;
        }
    }

    private bool CanDeleteAddonInProfile(ProfileModel? profile)
    {
        return AddonStore is { ElvUi: not null } && profile != null && profile.Types.Any(x => x.Mode == EAddonMode.Installed);
    }
    
    
    [RelayCommand(CanExecute = nameof(CanDeleteProfile))]
    private async Task DeleteProfileAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var group = ProfileStore.CurrentGroup;
            var profile = ProfileStore.CurrentProfile;
            if (group == null || profile == null)
            {
                return;
            }

            IsBusy = true;

            var result = MessageBox.Show("Удалить текущий профиль?", "Удаление", MessageBoxButton.OKCancel,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.OK)
            {
                if (group.SubProfiles.Remove(profile))
                {
                    await AppSettings.SaveProfileAsync(group, cancellationToken);
                }
            }

            IsBusy = false;
        }
        catch (OperationCanceledException e)
        {
            //logger.Log
            // ignore
        }
        catch (Exception e)
        {
            IsBusy = false;
        }
        finally
        {
            IsBusy = false;
        }
    }
    
    private bool CanDeleteProfile()
    {
        return ProfileStore.CurrentProfile != null;
    }

    // [RelayCommand]
    // private async Task AddProfileAsync(CancellationToken cancellationToken = default)
    // {
    //     await DialogService.ShowDialog<AddProfileGroupViewModel>(vm =>
    //     {
    //         vm.ExistingNames = [.. AppSettings.Profiles.Select(profile => profile.Name)];
    //         
    //         return Task.CompletedTask;
    //     }, postClosingAction: async (vm, res) =>
    //     {
    //         if (!res)
    //         {
    //             return;
    //         }
    //
    //         IsBusy = true;
    //         var group = new ProfileGroupModel { Name = vm.Name };
    //         AppSettings.Profiles.Add(group);
    //         ProfileStore.CurrentGroup = group;
    //         ClearAddonProfileStatus();
    //         await AppSettings.SaveProfileAsync(group, cancellationToken);
    //         await SaveApplicationSettingsAsync(cancellationToken);
    //         NotifyProfileCommands();
    //         Title = $"Профиль - {group.Name} - {ApplicationStore.Version}";
    //         IsBusy = false;
    //     });
    // }

    [RelayCommand(CanExecute = nameof(CanAddSubprofile))]
    private async Task AddSubProfileAsync(CancellationToken cancellationToken = default)
    {
        var group = ProfileStore.CurrentGroup;
        if (group == null) return;

        await DialogService.ShowDialog<AddProfileViewModel>(async vm =>
        {
            vm.Profile = new ProfileModel();
            
            vm.ExistingNames = [.. group.SubProfiles.Select(profile => profile.Name)];
            vm.InstalledWows = [.. (await _registryService.GetWows()).Select(directory => directory.FullName)];
            vm.SelectedInstalledWow = vm.InstalledWows.FirstOrDefault();
        }, postClosingAction: async (vm, res) =>
        {
            if (!res) return;

            IsBusy = true;

            var existing = group.SubProfiles.FirstOrDefault(profile => profile.InstallLocation == vm.Profile.InstallLocation);

            if (existing != null)
            {
                IsBusy = false;
                MessageBox.Show("Профиль для данной игры уже создан. Отмена", "Добавление профиля", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            
            var selectedTypes = vm.Types.Where(x => x.IsChecked).Select(x => new GameTypeModel
            {
                Date = null,
                IsInstalled = false,
                Version = null,
                Type = x.Type
            }).ToList();


            selectedTypes.ForEach(x =>
            {
                x.PathToAddon = vm.Profile.GetAddonPath(x);
            });

            vm.Profile.Types = [..selectedTypes];
            
            group.SubProfiles.Add(vm.Profile);
            ProfileStore.CurrentProfile = vm.Profile;
            await AppSettings.SaveProfileAsync(group, cancellationToken);
            await SaveApplicationSettingsAsync(cancellationToken);
            NotifyProfileCommands();
            await UpdateAddonService.CheckAsync(cancellationToken);
            IsBusy = false;
        });
    }

    private bool CanAddSubprofile()
    {
        return ProfileStore.CurrentGroup != null;
    }

    [RelayCommand(CanExecute = nameof(CanEditProfile))]
    private async Task EditProfileAsync(CancellationToken cancellationToken = default)
    {
        var group = ProfileStore.CurrentGroup;
        var profile = ProfileStore.CurrentProfile;
        if (group != null && profile != null)
        {
            var oldProfile = new ProfileModel
            {
                Name = profile.Name,
                IsActive = profile.IsActive,
                // Новые типы
                Types = profile.Types,
                InstallLocation = profile.InstallLocation,
                IsForceInstall = profile.IsForceInstall,
                IsForceUpdate = profile.IsForceUpdate
            };

            await DialogService.ShowDialog<AddProfileViewModel>(async vm =>
            {
                vm.Title = "Редактировать подпрофиль";
                vm.OkButton = "Изменить";
                vm.Profile = profile;

                foreach (var type in vm.Types)
                {
                    var foundType = profile.Types.FirstOrDefault(x => x.Type == type.Type);

                    if (foundType != null)
                    {
                        type.IsChecked = true;
                    }
                }
                
                vm.ExistingNames =
                [
                    .. group.SubProfiles
                        .Where(item => !ReferenceEquals(item, profile))
                        .Select(item => item.Name)
                ];
                vm.InstalledWows = [.. (await _registryService.GetWows()).Select(di => di.FullName)];
                vm.SelectedInstalledWow = vm.InstalledWows.FirstOrDefault(path => path == profile.InstallLocation);
            }, postClosingAction: async (vm, res) =>
            {

                if (res)
                {
                    IsBusy = true;
                    
                    var selectedTypes = vm.Types.Where(x => x.IsChecked).Select(x => new GameTypeModel
                    {
                        Date = null,
                        IsInstalled = false,
                        Version = string.Empty,
                        Type = x.Type
                    }).ToList();

                    selectedTypes.ForEach(x =>
                    {
                        x.PathToAddon = vm.Profile.GetAddonPath(x);
                    });

                    profile.Types = [.. selectedTypes];
                    
                    await AppSettings.SaveProfileAsync(group, cancellationToken);
                    NotifyProfileCommands();
                    await UpdateAddonService.CheckAsync(cancellationToken);
                    Title = $"Профиль - {group.Name} - {ApplicationStore.Version}";
                    IsBusy = false;
                }
                else
                {
                    profile.Name = oldProfile.Name;
                    profile.IsActive = oldProfile.IsActive;
                    profile.Types = oldProfile.Types;
                    profile.InstallLocation = oldProfile.InstallLocation;
                    profile.IsForceInstall = oldProfile.IsForceInstall;
                    profile.IsForceUpdate = oldProfile.IsForceUpdate;
                }
            });
        }
    }

    private bool CanEditProfile()
    {
        return ProfileStore.CurrentProfile != null;
    }

    [RelayCommand(CanExecute = nameof(CanAddGroup))]
    private async Task AddGroupAsync(CancellationToken cancellationToken = default)
    {
        await DialogService.ShowDialog<AddProfileGroupViewModel>(vm =>
        {
            vm.Title = "Добавить группу профилей";
            vm.OkButton = "Сохранить";
            
            vm.ExistingNames =
            [
                .. AppSettings.Profiles
                    .Select(item => item.Name)
            ];
            return Task.CompletedTask;
        }, postClosingAction: async (vm, res) =>
        {
            Debug.WriteLine("Добавление группы");
            
            if (!res) return;

            IsBusy = true;
            

            var imageDirectory = GetImageDirectory();
            
            var imageFileName = Path.GetFileName(vm.ImagePath);
            
            var destPath = Path.Combine(Path.Combine(imageDirectory, imageFileName));

            if (!string.IsNullOrEmpty(vm.ImagePath))
            {
                File.Copy(vm.ImagePath, destPath, true);
            }

            var group = new GroupModel
            {
                ImagePath = !string.IsNullOrEmpty(vm.ImagePath) ? destPath : vm.ImagePath,
                Name = vm.Name,
                Description = vm.Description
            };

            AppSettings.CurrentProfile = group.Name;
            await AppSettings.SaveProfileAsync(group, cancellationToken);
            // if (!string.Equals(oldName, group.Name, StringComparison.Ordinal))
            // {
            //     DeleteProfileGroupFile(oldName);
            // }
            await SaveApplicationSettingsAsync(cancellationToken);

            AppSettings.Profiles.Add(group);
            ProfileStore.CurrentGroup = group;
            
            Title = $"Группа - {group.Name} - {ApplicationStore.Version}";
            IsBusy = false;
            
            Debug.WriteLine("Добавление группы успешно");
        });
    }

    private bool CanAddGroup() => !IsBusy;

    private string GetImageDirectory()
    {
        var assemblyName = Assembly.GetExecutingAssembly().GetName().Name;
        var imageDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            assemblyName!, "Images");
            
        Directory.CreateDirectory(imageDirectory);
        
        return imageDirectory;
    }
    
    [RelayCommand(CanExecute = nameof(CanEditGroup))]
    private async Task EditGroupAsync(CancellationToken cancellationToken = default)
    {
        var group = ProfileStore.CurrentGroup;
        if (group == null) return;

        var oldImagePath = group.ImagePath;
        var oldName = group.Name;
        var oldDescription = group.Description;
        await DialogService.ShowDialog<AddProfileGroupViewModel>(vm =>
        {
            vm.Title = "Переименовать группу профилей";
            vm.OkButton = "Сохранить";
            vm.Name = oldName;
            vm.Description = oldDescription;
            vm.ImagePath = oldImagePath;
            vm.ExistingNames =
            [
                .. AppSettings.Profiles
                    .Where(item => !ReferenceEquals(item, group))
                    .Select(item => item.Name)
            ];
            return Task.CompletedTask;
        }, postClosingAction: async (vm, res) =>
        {
            if (!res) return;

            try
            {
                IsBusy = true;

                var imageDirectory = GetImageDirectory();
                Directory.CreateDirectory(imageDirectory);

                if (string.IsNullOrWhiteSpace(vm.ImagePath))
                {
                    // Пользователь очистил картинку
                    group.ImagePath = null;
                }
                else if (!string.Equals(vm.ImagePath, oldImagePath, StringComparison.OrdinalIgnoreCase) &&
                         File.Exists(vm.ImagePath))
                {
                    // Выбрана новая картинка (сравниваем полные пути, а не только имена!)
                    var imageFileName = Path.GetFileName(vm.ImagePath);
                    var destPath = Path.Combine(imageDirectory, imageFileName);

                    // Если в папке Images уже есть файл с таким именем — генерируем уникальное имя, 
                    // чтобы не перезаписать заблокированный WPF-ом старый файл
                    if (File.Exists(destPath) && !string.Equals(Path.GetFullPath(vm.ImagePath),
                            Path.GetFullPath(destPath), StringComparison.OrdinalIgnoreCase))
                    {
                        var nameWithoutExt = Path.GetFileNameWithoutExtension(imageFileName);
                        var ext = Path.GetExtension(imageFileName);
                        destPath = Path.Combine(imageDirectory, $"{nameWithoutExt}_{Guid.NewGuid():N}{ext}");
                    }

                    if (!string.Equals(Path.GetFullPath(vm.ImagePath), Path.GetFullPath(destPath),
                            StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(vm.ImagePath, destPath, true);
                    }

                    group.ImagePath = destPath;
                }

                group.Name = vm.Name;
                group.Description = vm.Description;
                AppSettings.CurrentProfile = group.Name;
                await AppSettings.SaveProfileAsync(group, cancellationToken);

                if (!string.Equals(oldName, group.Name, StringComparison.Ordinal))
                {
                    DeleteProfileGroupFile(oldName);
                }

                await SaveApplicationSettingsAsync(cancellationToken);
                Title = $"Группа - {group.Name} - {ApplicationStore.Version}";

                // Удаляем старый файл, если путь изменился
                if (!string.IsNullOrWhiteSpace(oldImagePath) &&
                    !string.Equals(oldImagePath, group.ImagePath, StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(oldImagePath))
                {
                    try
                    {
                        File.Delete(oldImagePath);
                    }
                    catch (IOException ex)
                    {
                        Debug.WriteLine(ex.Message);
                    }
                }
            }
            finally
            {
                IsBusy = false;
            }
        });
    }

    private bool CanEditGroup() => ProfileStore.CurrentGroup != null;

    [RelayCommand(CanExecute = nameof(CanDeleteGroup))]
    private async Task DeleteGroupAsync(CancellationToken cancellationToken = default)
    {
        var group = ProfileStore.CurrentGroup;
        if (group == null || AppSettings.Profiles.Count <= 1) return;
    
        IsBusy = true;
        var oldName = group.Name;
        AppSettings.Profiles.Remove(group);
        ProfileStore.CurrentGroup = AppSettings.Profiles.FirstOrDefault();
        DeleteProfileGroupFile(oldName);
 
        await SaveApplicationSettingsAsync(cancellationToken);
        NotifyProfileCommands();

        ProfileStore.CurrentProfile = ProfileStore.CurrentGroup?.SubProfiles.FirstOrDefault();
        
        Title = $"Группа - {ProfileStore.CurrentGroup?.Name ?? "Нет данных"} - {ApplicationStore.Version}";
        await UpdateAddonService.CheckAsync(cancellationToken);
        IsBusy = false;
    }

    private bool CanDeleteGroup() => ProfileStore.CurrentGroup != null && AppSettings.Profiles.Count > 1;

    private static void DeleteProfileGroupFile(string profileName)
    {
        var assemblyName = Assembly.GetExecutingAssembly().GetName().Name;
        var profileDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), assemblyName!);
        var profileFile = Path.Combine(profileDirectory, $"{profileName}.prof");
        if (File.Exists(profileFile))
        {
            File.Delete(profileFile);
        }
    }

    [RelayCommand]
    private async Task ChangeGroupAsync(GroupModel? group, CancellationToken cancellationToken = default)
    {
        NotifyProfileCommands();
        try
        {
            if(group == null) return;
            
            IsBusy = true;

            ProfileStore.CurrentGroup = group;
            AppSettings.CurrentProfile = group.Name;
    
            IsBusy = false;
        }
        catch (Exception e)
        {
            Debug.WriteLine(e);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ProfileSelectedAsync(ProfileModel? profile, CancellationToken cancellationToken = default)
    {
        NotifyProfileCommands();
        try
        {
            //if (group == null) return;

            IsBusy = true;

            //if (ProfileStore.CurrentProfile == null)
            //{
            //    ClearAddonProfileStatus();
            //}

            await UpdateSelectedAsync(cancellationToken);
            await UpdateAddonService.CheckAsync(cancellationToken);

            IsBusy = false;
        }
        catch (Exception e)
        {
            Debug.WriteLine(e);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ShowViewAsync(CancellationToken cancellationToken = default)
    {
        DialogService.ToggleHide<MainViewModel>();
        IsVisible = !IsVisible;

        var name = Assembly.GetExecutingAssembly().GetName().Name;
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            name!);

        if (!IsVisible)
        {
            AppSettings.StartMinimize = true;
            AddonStore.ElapsedTime.Start();
            ApplicationStore.ElapsedTime.Start();
        }
        else
        {
            AppSettings.StartMinimize = false;
            AddonStore.ElapsedTime.Stop();
            ApplicationStore.ElapsedTime.Stop();
        }

        await using var stream =
            new FileStream(Path.Combine(dir, "appsettings.json"), FileMode.Create, FileAccess.Write,
                FileShare.Write);

        var options = new JsonSerializerOptions
        {
            Converters = { new JsonStringEnumConverter() }
        };

        await JsonSerializer.SerializeAsync(stream, AppSettings, options, cancellationToken);

    }

    [RelayCommand]
    private Task ShowNewVersionAsync(CancellationToken cancellationToken = default)
    {
        DialogService.Show<NewVersionViewModel>();
        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task ClosingAsync(CancellationToken cancellationToken = default)
    {
        DialogService.Hide<MainViewModel>();
        
        var name = Assembly.GetExecutingAssembly().GetName().Name;
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            name!);

        AppSettings.StartMinimize = true;
        
        await using var stream =
            new FileStream(Path.Combine(dir, "appsettings.json"), FileMode.Create, FileAccess.Write,
                FileShare.Write);

        var options = new JsonSerializerOptions
        {
            Converters = { new JsonStringEnumConverter() }
        };

        await JsonSerializer.SerializeAsync(stream, AppSettings, options, cancellationToken);

        IsVisible = false;
        AddonStore.ElapsedTime.Start();
        ApplicationStore.ElapsedTime.Start();
    }

    [RelayCommand]
    private async Task SettingsAsync(CancellationToken cancellationToken = default)
    {
        await DialogService.ShowDialog<SettingsViewModel>(vm =>
        {
            try
            {
                vm.StartMinimized = AppSettings.StartMinimize;
                vm.CurrentProfile = AppSettings.CurrentProfile;

                vm.Theme = AppSettings.Theme;
                vm.UseSystemAccentColor = AppSettings.UseSystemAccentColor;

                if (!string.IsNullOrEmpty(AppSettings.AccentColor))
                {
                    var color = (Color)ColorConverter.ConvertFromString(AppSettings.AccentColor);

                    // Если цвет был добавлен пользовательски
                    var foundNewColor = vm.AccentColors.FirstOrDefault(x => x.Color == color);
                    if (foundNewColor == null)
                    {
                        vm.AccentColors.Add(new SolidColorBrush(color));

                        foundNewColor = vm.AccentColors.FirstOrDefault(x => x.Color == color);
                    }

                    //else
                    //{
                    vm.AccentColor = foundNewColor;
                    //}
                }

                vm.UpdateApplicationSettings.Type = AppSettings.UpdateAppInfo.Type;
                vm.UpdateApplicationSettings.Interval = AppSettings.UpdateAppInfo.Interval;

                vm.UpdateAddonSettings.Type = AppSettings.UpdateAddonInfo.Type;
                vm.UpdateAddonSettings.Interval = AppSettings.UpdateAddonInfo.Interval;
                return Task.CompletedTask;
            }
            catch (Exception exception)
            {
                return Task.FromException(exception);
            }
        }, postClosingAction: async (vm, res) =>
        {
            if (res)
            {
                AppSettings.Theme = vm.Theme;
                AppSettings.UseSystemAccentColor = vm.UseSystemAccentColor;
                AppSettings.AccentColor = vm.AccentColor?.Color.ToString();

                AppSettings.UpdateAppInfo.Type = vm.UpdateApplicationSettings.Type;
                AppSettings.UpdateAppInfo.Interval = vm.UpdateApplicationSettings.Interval;

                AppSettings.UpdateAddonInfo.Type = vm.UpdateAddonSettings.Type;
                AppSettings.UpdateAddonInfo.Interval = vm.UpdateAddonSettings.Interval;

                var name = Assembly.GetExecutingAssembly().GetName().Name;
                var dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    name!);
                
                await using var stream = new FileStream(Path.Combine(dir, "appsettings.json"), FileMode.Create,
                    FileAccess.Write,
                    FileShare.Write);
                var options = new JsonSerializerOptions
                {
                    Converters = { new JsonStringEnumConverter() }
                };

                await JsonSerializer.SerializeAsync(stream, AppSettings, options, cancellationToken);
            }
            else
            {
                AccentThemeManager.SetTheme(AppSettings.Theme, vm.UseSystemAccentColor ? null : (Color?)ColorConverter.ConvertFromString(AppSettings.AccentColor));
                
                // App.ApplyTheme(AppSettings);
                // App.ApplyAccentColor(AppSettings.UseSystemAccentColor
                //     ? null
                //     : (Color?)ColorConverter.ConvertFromString(AppSettings.AccentColor));
            }
        });
    }

    [RelayCommand]
    private async Task UpdateSelectedAsync(CancellationToken token = default)
    {
        if (ProfileStore.CurrentGroup != null)
        {
            AppSettings.CurrentProfile = ProfileStore.CurrentGroup.Name;
            await AppSettings.SaveProfileAsync(ProfileStore.CurrentGroup, token);
            await SaveApplicationSettingsAsync(token);
            Title = $"Группа - {AppSettings.CurrentProfile} - {ApplicationStore.Version}";
        }
    }

    private async Task SaveApplicationSettingsAsync(CancellationToken cancellationToken = default)
    {
        var assemblyName = Assembly.GetExecutingAssembly().GetName().Name;
        var appDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            assemblyName!);
        Directory.CreateDirectory(appDirectory);

        var options = new JsonSerializerOptions
        {
            Converters = { new JsonStringEnumConverter() }
        };

        await using var stream = new FileStream(
            Path.Combine(appDirectory, "appsettings.json"),
            FileMode.Create,
            FileAccess.Write,
            FileShare.Write);
        await JsonSerializer.SerializeAsync(stream, AppSettings, options, cancellationToken);
    }

    private void NotifyProfileCommands()
    {
        EditProfileCommand.NotifyCanExecuteChanged();
        //DeleteProfileCommand.NotifyCanExecuteChanged();
        EditGroupCommand.NotifyCanExecuteChanged();
        //DeleteGroupCommand.NotifyCanExecuteChanged();
    }

    // private void ClearAddonProfileStatus()
    // {
    //     AddonStore.ElvUi = null;
    //     AddonStore.Mode = EAddonMode.None;
    //     AddonStore.PathToAddons = string.Empty;
    //     AddonStore.TextVersionInfo = "В группе нет подпрофилей";
    //     AddonStore.UpdateText = "Обновить";
    //     AddonStore.UpdateToolTipText = string.Empty;
    //     AddonStore.InstallTime = default;
    // }

    [RelayCommand]
    private Task ExitAsync(CancellationToken cancellationToken = default)
    {
        Application.Current.Shutdown();
        
        return Task.CompletedTask;
    }

    public void Receive(ProfileChangedMessage message)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            AddSubProfileCommand.NotifyCanExecuteChanged();

            CheckAddonInProfileCommand.NotifyCanExecuteChanged();
            DeleteAddonInProfileCommand.NotifyCanExecuteChanged();

            InstallAddonCommand.NotifyCanExecuteChanged();
            CheckAddonCommand.NotifyCanExecuteChanged();
            DeleteAddonCommand.NotifyCanExecuteChanged();

            EditProfileCommand.NotifyCanExecuteChanged();
            DeleteProfileCommand.NotifyCanExecuteChanged();
        });
    }
}
