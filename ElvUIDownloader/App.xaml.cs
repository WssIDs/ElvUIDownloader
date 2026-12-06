using ElvUIDownloader.DI;
using ElvUIDownloader.Hosted;
using ElvUIDownloader.Hosted.Extensions;
using ElvUIDownloader.Models;
using ElvUIDownloader.Services;
using ElvUIDownloader.Stores;
using ElvUIDownloader.Utils;
using ElvUIDownloader.ViewModels;
using ElvUIDownloader.Views.Base;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using Serilog.Events;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using YandexDisk.API.Client.DI;

#pragma warning disable WPF0001 // ThemeMode помечен как experimental

namespace ElvUIDownloader
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App
    {
        private readonly IHost _host;
        private bool _notificationsRegistered;

        public App()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;

            var builder = Host.CreateDefaultBuilder();

            builder
                .ConfigureAppConfiguration((_, configBuilder) =>
                {
                    const string applicationSettingsFileName = "appsettings.json";

                    var name = Assembly.GetExecutingAssembly().GetName().Name;

                    var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        name!);

                    if (File.Exists(Path.Combine(dir, applicationSettingsFileName)))
                    {
                        configBuilder
                            .SetBasePath(dir)
                            .AddJsonFile(applicationSettingsFileName, optional: false, reloadOnChange: true);
                    }
                    else
                    {
                        configBuilder
                            .SetBasePath(Directory.GetCurrentDirectory())
                            .AddJsonFile(applicationSettingsFileName, optional: false, reloadOnChange: true);
                    }
                })
                .UseSerilog((_, config) =>
                {
                    var name = Assembly.GetExecutingAssembly().GetName().Name;
                    var dir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        name!);

                    if (!Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }

                    var logFilePath = Path.Combine(dir, "logs", "log-.log");

                    config
                        .WriteTo.Console(restrictedToMinimumLevel: LogEventLevel.Debug) // Write Debug+ logs to the console
                        .WriteTo.Debug()
                        .WriteTo.File(
                            path: logFilePath,
                            rollingInterval: RollingInterval.Day, // Create a new log file daily
                            restrictedToMinimumLevel: LogEventLevel.Debug, // Write Debug+ logs to the file
                            rollOnFileSizeLimit: true,
                            fileSizeLimitBytes: 10000000, // Limit file size to 10MB
                            retainedFileCountLimit: 7
                        );
                })
                .ConfigureServices((_, services) =>
                {
                    // ...

                    services.AddHttpClient("TukuiClient", client =>
                    {
                        client.BaseAddress = new Uri("https://api.tukui.org/v1/");
                    });

                    services.AddYandexDiskApi(options =>
                    {
                        options.AccessToken = "y0_AgAAAAAYlmlrAArc2QAAAADyqLtfppXHAPaNQySw1s5gN0ZovfovCq8";
                    });

                    // Config
                    services.AddSingleton<AppSettings>();

                    // Dialog
                    services.AddSingleton<DialogService>();
                    // Registry
                    services.AddSingleton<RegistryService>();

                    // Stores
                    services.AddSingleton<ProfileStore>();
                    services.AddSingleton<AddonStore>();
                    services.AddSingleton<ApplicationStore>();

                    // Update Services
                    services.AddSingleton<UpdateAddonService>();
                    services.AddSingleton<UpdateApplicationService>();

                    var viewModels = Assembly.GetExecutingAssembly().GetTypes()
                        .Where(t => t.BaseType == typeof(ViewModelBase));

                    foreach (var viewModel in viewModels)
                    {
                        services.AddTransient(viewModel);
                    }

                    var views = Assembly.GetExecutingAssembly().GetTypes().Where(t => t.BaseType == typeof(BaseView));

                    foreach (var view in views)
                    {
                        services.AddKeyedTransient(view, view.Name);
                    }


                    //services.AddHostedService<CheckInfoAddonBackgroundService>();
                    // Background
                    
                    services.AddBackgroundService<UpdateAddonBackgroundService>();
                    services.AddBackgroundService<UpdateApplicationBackgroundService>();
                    
                    // Установка
                    services.AddBackgroundService<InstallAddonBackgroundService>();
                    services.AddBackgroundService<InstallApplicationBackgroundService>();
                });

            _host = builder.Build();
        }

        private async void App_OnStartup(object sender, StartupEventArgs e)
        {
            try
            {
                try
                {
                    AppNotificationManager.Default.NotificationInvoked += OnNotificationInvoked;
                    AppNotificationManager.Default.Register();
                    _notificationsRegistered = true;
                }
                catch (Exception notificationException)
                {
                    Debug.WriteLine($"Не удалось зарегистрировать уведомления: {notificationException}");
                }
                
                SimpleIoC.ServiceProvider = _host.Services;

                var configuration = _host.Services.GetRequiredService<IConfiguration>();

                var appSettings = _host.Services.GetRequiredService<AppSettings>();
                configuration.Bind(appSettings);

                var profileStore = _host.Services.GetRequiredService<ProfileStore>();

                // Older builds changed this flag whenever the window was hidden, which
                // caused every later launch to start in the tray. Start visibly instead.
                // if (appSettings.StartMinimize)
                // {
                //     //appSettings.StartMinimize = false;
                //     await SaveApplicationSettingsAsync(appSettings);
                // }

                await appSettings.LoadProfilesAsync();

                if (!string.IsNullOrEmpty(appSettings.CurrentProfile))
                {
                    profileStore.CurrentGroup = appSettings.Profiles.FirstOrDefault(x => x.Name == appSettings.CurrentProfile);

                    //if(profileStore.CurrentGroup != null)
                    //{
                    //    profileStore.CurrentProfile = profileStore.CurrentGroup.SubProfiles.FirstOrDefault();
                    //}
                }

                // Применение темы и цветов

                AccentThemeManager.SetTheme(appSettings.Theme, appSettings.UseSystemAccentColor ? null : (Color?)ColorConverter.ConvertFromString(appSettings.AccentColor));
                
                // ApplyTheme(appSettings);
                // ApplyAccentColor(appSettings.UseSystemAccentColor ? null : (Color?)ColorConverter.ConvertFromString(appSettings.AccentColor));

                var tokenSource = new CancellationTokenSource();

                var dialogService = _host.Services.GetRequiredService<DialogService>();

                if (appSettings.StartMinimize)
                {
                    await dialogService.ShowHidden<MainViewModel>(postLoadingAction: async vm =>
                    {
                        var applicationTask = vm.UpdateApplicationService.CheckAsync(tokenSource.Token);
                        var addonTask = vm.UpdateAddonService.CheckInfoAsync(tokenSource.Token);

                        await Task.WhenAll(applicationTask, addonTask);
                    
                        await vm.UpdateAddonService.CheckAsync(tokenSource.Token);

                        if (vm.ApplicationStore.IsNeedUpdate)
                        {
                            var notification = new AppNotificationBuilder()
                                .AddText("Обновление приложения")
                                .AddArgument("update_action", "check_update")
                                .AddText($"Обновление загружено. Новая версия - {vm.ApplicationStore.UpdateVersion}{Environment.NewLine}Обновить?")

                                .AddButton(new AppNotificationButton("Да")
                                    .AddArgument("update_action", "confirm_update"))
                                .AddButton(new AppNotificationButton("Отмена")
                                    .AddArgument("action", "dismiss"))
                                .BuildNotification();

                            TryShowNotification(notification);
                        }

                        Debug.WriteLine("Show WND Hidden");
                    });
                }
                else
                {
                    dialogService.Show<MainViewModel>(postLoadingAction: async vm =>
                    {
                        var applicationTask = vm.UpdateApplicationService.CheckAsync(tokenSource.Token);
                        var addonTask = vm.UpdateAddonService.CheckInfoAsync(tokenSource.Token);

                        await Task.WhenAll(applicationTask, addonTask);

                        await vm.UpdateAddonService.CheckAsync(tokenSource.Token);

                        if (vm.ApplicationStore.IsNeedUpdate)
                        {
                            var notification = new AppNotificationBuilder()
                                .AddText("Обновление приложения")
                                .AddArgument("update_action", "check_update")
                                .AddText(
                                    $"Обновление загружено. Новая версия - {vm.ApplicationStore.UpdateVersion}{Environment.NewLine}Обновить?")

                                .AddButton(new AppNotificationButton("Да")
                                    .AddArgument("update_action", "confirm_update"))
                                .AddButton(new AppNotificationButton("Отмена")
                                    .AddArgument("action", "dismiss"))
                                .BuildNotification();

                            TryShowNotification(notification);
                        }

                        Debug.WriteLine("Show WND");
                    });
                }

                await _host.RunAsync(token: tokenSource.Token);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.ToString());
                MessageBox.Show(ex.ToString(), "Не удалось запустить ElvUI Downloader", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static async Task SaveApplicationSettingsAsync(AppSettings appSettings)
        {
            var name = Assembly.GetExecutingAssembly().GetName().Name;
            var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), name!);
            Directory.CreateDirectory(directory);

            var options = new System.Text.Json.JsonSerializerOptions
            {
                Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
            };

            var data = System.Text.Json.JsonSerializer.Serialize(appSettings, options);
            await File.WriteAllTextAsync(Path.Combine(directory, "appsettings.json"), data);
        }

        private async void OnNotificationInvoked(AppNotificationManager sender, AppNotificationActivatedEventArgs args)
        {
            try
            {
                var updateApplicationService = _host.Services.GetRequiredService<UpdateApplicationService>();

                if (string.IsNullOrEmpty(args.Argument)) return;

                if (!args.Arguments.TryGetValue("update_action", out var action))
                {
                    return;
                }

                switch (action)
                {
                    case "confirm_update":
                    {
                        await updateApplicationService.InstallAsync();
                        break;
                    }
                    case "cancel_update":
                    {
                        break;
                    }
                    case "check_update":
                    {
                        break;
                    }
                }
            }
            catch (Exception exception)
            {
                Debug.WriteLine($"Не удалось обработать действие уведомления: {exception}");
            }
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

        protected override void OnExit(ExitEventArgs e)
        {
            if (_notificationsRegistered)
            {
                try
                {
                    AppNotificationManager.Default.Unregister();
                }
                catch (Exception exception)
                {
                    Debug.WriteLine($"Не удалось снять регистрацию уведомлений: {exception}");
                }
            }

            base.OnExit(e);
        }
    }
}
