using System.Windows;
using ElvUIDownloader.Views.Base;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;

namespace ElvUIDownloader.DI;

public class DialogService(IServiceProvider provider)
{
    /// <summary>
    /// 
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <returns></returns>
    public T GetViewModel<T>() where T : ViewModelBase
    {
        return provider.GetRequiredService<T>();
    }

    public void Show<T>(Func<T, Task>? preLoadingAction = null, Func<T, Task>? postLoadingAction = null, Func<T, Task>? postClosingAction = null) where T : ViewModelBase
    {
        var name = typeof(T).Name.Replace("Model", string.Empty);
        var vm = provider.GetRequiredService<T>();

        preLoadingAction?.Invoke(vm);

        var type = Assembly.GetExecutingAssembly().GetTypes().FirstOrDefault(t => t.Name == name);

        if (type == null) return;
        if (provider.GetRequiredKeyedService(type, name) is not IWindow view) return;

        view.SetContext(vm);

        view.OnViewLoaded += ViewLoaded;
        view.OnViewClosed += ViewClosed;

        view.ShowView();
        return;

        void ViewLoaded(object? sender, EventArgs args)
        {
            postLoadingAction?.Invoke(vm);
            view.OnViewLoaded -= ViewLoaded;
        }

        void ViewClosed(object? sender, EventArgs e)
        {
            postClosingAction?.Invoke(vm);
            view.OnViewClosed -= ViewClosed;
        }
    }

    public Task ShowDialog<T>(Func<T, Task>? preLoadingAction = null, Func<T, Task>? postLoadingAction = null, Func<T, bool, Task>? postClosingAction = null) where T : ViewModelBase
    {
        try
        {
            var wnd = Application.Current.Windows.OfType<IWindow>().LastOrDefault(w => w.IsActive);

            //if (wnd == null) return;

            var name = typeof(T).Name.Replace("Model", string.Empty);

            var vm = provider.GetRequiredService<T>();

            preLoadingAction?.Invoke(vm);

            var type = Assembly.GetExecutingAssembly().GetTypes().FirstOrDefault(t => t.Name == name);

            if (type == null || provider.GetRequiredKeyedService(type, name) is not IWindow view) return Task.CompletedTask;

            if (wnd != null)
            {
                view.SetOwner(wnd);
            }
            else
            {
                view.SetPosition(WindowStartupLocation.CenterScreen);
            }

            view.SetContext(vm);

            view.OnViewLoaded += ViewLoaded;

            var res = view.ShowView(true);

            var result = res == true;

            postClosingAction?.Invoke(vm, result);
            return Task.CompletedTask;

            void ViewLoaded(object? sender, EventArgs args)
            {
                postLoadingAction?.Invoke(vm);
                view.OnViewLoaded -= ViewLoaded;
            }
        }
        catch (Exception exception)
        {
            return Task.FromException(exception);
        }
    }

    public async Task ShowHidden<T>(Func<T, Task>? preLoadingAction = null, Func<T, Task>? postLoadingAction = null, Func<T, Task>? postClosingAction = null) where T : ViewModelBase
    {
        var name = typeof(T).Name.Replace("Model", string.Empty);
        var vm = provider.GetRequiredService<T>();

        preLoadingAction?.Invoke(vm);

        var type = Assembly.GetExecutingAssembly().GetTypes().FirstOrDefault(t => t.Name == name);

        if (type == null) return;
        if (provider.GetRequiredKeyedService(type, name) is not IWindow view) return;
        view.SetContext(vm);

        var loadedTcs = new TaskCompletionSource<bool>();

        view.OnViewLoaded += ViewLoaded;
        view.OnViewClosed += ViewClosed;

        if (view is not Window wnd) return;

        // 2. Секрет: запоминаем, где окно ДОЛЖНО открыться (например, по центру)
        var originalWindowStartupLocation = wnd.WindowStartupLocation;

        // Временно отключаем центрирование, чтобы принудительно выкинуть окно за экран
        wnd.WindowStartupLocation = WindowStartupLocation.Manual;
        wnd.Left = -32000;
        wnd.Top = -32000;

        // 3. Вызываем Show! Окно открывается в "космосе", пользователь НЕ видит белой вспышки
        view.ShowView();

        // 4. Ждем, пока WPF полностью отрисует окно и все его меню в памяти
        await loadedTcs.Task;

        if (postLoadingAction != null)
        {
            await postLoadingAction.Invoke(vm);
        }

        await Task.Delay(500);

        switch (originalWindowStartupLocation)
        {
            ////// 5. Окно готово! Возвращаем его на законное место
            case WindowStartupLocation.CenterScreen:
            {
                // Центрируем окно вручную на правильном мониторе
                var screenWidth = SystemParameters.PrimaryScreenWidth;
                var screenHeight = SystemParameters.PrimaryScreenHeight;
                wnd.Left = (screenWidth - wnd.ActualWidth) / 2;
                wnd.Top = (screenHeight - wnd.ActualHeight) / 2;
                break;
            }
            case WindowStartupLocation.CenterOwner when wnd.Owner != null:
                wnd.Left = wnd.Owner.Left + (wnd.Owner.Width - wnd.ActualWidth) / 2;
                wnd.Top = wnd.Owner.Top + (wnd.Owner.Height - wnd.ActualHeight) / 2;
                break;
            case WindowStartupLocation.Manual:
                break;
            default:
                // Если координаты были жестко заданы, возвращаем их (например, в 0, 0 или дефолт)
                wnd.Left = 100;
                wnd.Top = 100;
                break;
        }

        return;

        // Локальные функции
        void ViewLoaded(object? sender, EventArgs args)
        {
            view.OnViewLoaded -= ViewLoaded;
            loadedTcs.SetResult(true); // Разблокируем await

            if (view is not Window window) return;

            window.Visibility = Visibility.Hidden;
        }

        void ViewClosed(object? sender, EventArgs e)
        {
            view.OnViewClosed -= ViewClosed;
            postClosingAction?.Invoke(vm);
        }
    }

    public void ToggleHide<T>() where T : ViewModelBase
    {
        var name = typeof(T).Name.Replace("Model", string.Empty);

        var view = Application.Current.Windows.OfType<IWindow>()
            .FirstOrDefault(w => w.GetContext<T>().GetType().Name == typeof(T).Name);

        if (view == null) return;
        if (view.IsVisible())
        {
            view.Hide();
        }
        else
        {
            view.ShowView();

            if (view.GetState() == WindowState.Minimized)
            {
                view.SetState(WindowState.Normal);
            }

            view.UpdateLayout();
        }
    }

    public void UnHide<T>() where T : ViewModelBase
    {
        var name = typeof(T).Name.Replace("Model", string.Empty);

        var view = Application.Current.Windows.OfType<IWindow>()
            .FirstOrDefault(w => w.GetContext<ViewModelBase>() is T);

 
        if (view == null) return;

        if (!view.IsVisible())
        {
            view.ShowView();
        }

        if (view.GetState() == WindowState.Minimized)
        {
            view.SetState(WindowState.Normal);
        }

        view.UpdateLayout();
    }

    public void Hide<T>() where T : ViewModelBase
    {
        var name = typeof(T).Name.Replace("Model", string.Empty);

        var view = Application.Current.Windows.OfType<IWindow>()
            .FirstOrDefault(w => w.GetContext<T>().GetType().Name == typeof(T).Name);

        if (view == null) return;

        if (view.IsVisible())
        {
            view.Hide();
        }
    }

    public OpenFolderDialogResult OpenFolderDialog(string title = "Выберите директорию", string? initialDirectory = null)
    {
        var dialog = new OpenFolderDialog
        {
            Title = title,
            InitialDirectory = initialDirectory
        };

        var res = dialog.ShowDialog();

        var result = new OpenFolderDialogResult();

        if (res == true)
        {
            result.Result = true;
            result.SelectedDirectory = dialog.FolderName;
        }
        else
        {
            result.Result = false;
        }

        return result;
    }
    
    public OpenFileDialogResult OpenFileDialog(string title = "Выберите изображение", string filter = "Изображения (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp|Все файлы (*.*)|*.*", string? initialDirectory = null)
    {
        var dialog = new OpenFileDialog
        {
            Title = title,
            InitialDirectory = initialDirectory,
            Filter = filter
        };

        var res = dialog.ShowDialog();

        var result = new OpenFileDialogResult();

        if (res == true)
        {
            result.Result = true;
            result.SelectedFileName = dialog.FileName;
        }
        else
        {
            result.Result = false;
        }

        return result;
    }
}