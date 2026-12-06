using System.Drawing;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using EarShare.App.ViewModels;
using EarShare.Audio;
using EarShare.Core.Session;
using EarShare.ListenAlong;
using Forms = System.Windows.Forms;

namespace EarShare.App;

public partial class App : System.Windows.Application
{
    private MainViewModel? _viewModel;
    private SharingSession? _session;
    private Forms.NotifyIcon? _trayIcon;
    private MainWindow? _mainWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;

        var deviceService = new WasapiDeviceService();
        var captureService = new WasapiCaptureService();
        var sinkFactory = new WasapiOutputSinkFactory();
        var clickPlayer = new WasapiAnchorClickPlayer();
        var profileStore = new ProfileStore();
        var listenAlong = new ListenAlongServer();

        _session = new SharingSession(
            deviceService,
            captureService,
            sinkFactory,
            clickPlayer,
            profileStore,
            listenAlong);

        _viewModel = new MainViewModel(deviceService, _session, listenAlong, profileStore, Dispatcher);
        _mainWindow = new MainWindow { DataContext = _viewModel };
        MainWindow = _mainWindow;

        SetupTrayIcon();
        _mainWindow.Show();
    }

    private void SetupTrayIcon()
    {
        Icon? icon = LoadTrayIcon();
        if (icon is null) return;

        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Show EarShare", null, (_, _) => ShowMainWindow());
        menu.Items.Add("Start / Stop sharing", null, (_, _) => Dispatcher.Invoke(() =>
        {
            if (_viewModel?.StartStopCommand.CanExecute(null) == true)
                _viewModel.StartStopCommand.Execute(null);
        }));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Dispatcher.Invoke(Shutdown));

        _trayIcon = new Forms.NotifyIcon
        {
            Icon = icon,
            Text = "EarShare v0.7.0",
            Visible = true,
            ContextMenuStrip = menu
        };
        _trayIcon.DoubleClick += (_, _) => ShowMainWindow();
    }

    private void ShowMainWindow()
    {
        Dispatcher.Invoke(() =>
        {
            if (_mainWindow is null) return;
            _mainWindow.Show();
            if (_mainWindow.WindowState == WindowState.Minimized)
                _mainWindow.WindowState = WindowState.Normal;
            _mainWindow.Activate();
        });
    }

    private static Icon? LoadTrayIcon()
    {
        try
        {
            Uri uri = new("pack://application:,,,/Assets/earshare.ico");
            var streamInfo = GetResourceStream(uri);
            if (streamInfo?.Stream is not null)
            {
                using Stream s = streamInfo.Stream;
                return new Icon(s);
            }
        }
        catch
        {
            // Tray icon is optional if resource unavailable.
        }
        return null;
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        CleanupResources();
        System.Windows.MessageBox.Show(
            $"EarShare hit an unexpected error and stopped audio cleanly:\n\n{e.Exception.Message}",
            "EarShare",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
        Shutdown();
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        CleanupResources();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        CleanupResources();
        base.OnExit(e);
    }

    private void CleanupResources()
    {
        try { _session?.Stop(); } catch { }
        try { _viewModel?.Dispose(); } catch { }
        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayIcon = null;
        }
    }
}
