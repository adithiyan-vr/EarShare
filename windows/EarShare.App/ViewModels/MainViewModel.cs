using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using EarShare.Core;
using EarShare.Core.Interfaces;
using EarShare.Core.Models;
using EarShare.Core.Session;

using MediaBrush = System.Windows.Media.Brush;

namespace EarShare.App.ViewModels;

public sealed class ThemeOptionViewModel : ObservableObject
{
    private bool _isSelected;

    public ThemeOptionViewModel(ThemePaletteDefinition def, bool isSelected)
    {
        Id = def.Id;
        Name = def.Name;
        ModeLabel = def.ModeLabel;
        BgSwatch = ThemeManager.CreateFrozenBrush(def.Bg);
        PrimarySwatch = ThemeManager.CreateFrozenBrush(def.Orb1);
        AccentSwatch = ThemeManager.CreateFrozenBrush(def.Orb2);
        _isSelected = isSelected;
    }

    public string Id { get; }
    public string Name { get; }
    public string ModeLabel { get; }
    public MediaBrush BgSwatch { get; }
    public MediaBrush PrimarySwatch { get; }
    public MediaBrush AccentSwatch { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class SelectableDeviceViewModel : ObservableObject
{
    private readonly Action _onSelectionChanged;
    private bool _isSelected;

    public SelectableDeviceViewModel(AudioDeviceInfo info, bool isSelected, Action onSelectionChanged)
    {
        Info = info;
        _isSelected = isSelected;
        _onSelectionChanged = onSelectionChanged;
    }

    public AudioDeviceInfo Info { get; }
    public string Id => Info.Id;
    public string FriendlyName => Info.FriendlyName;
    public string TypeBadge => Info.TypeBadge;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value))
            {
                _onSelectionChanged();
            }
        }
    }
}

public sealed class ActiveOutputViewModel : ObservableObject
{
    private readonly SharingSession _session;
    private readonly Action<ActiveOutputViewModel> _openSyncHelper;

    private string _label;
    private int _volumePercent;
    private bool _isMuted;
    private int _delayMs;
    private bool _isConnected;
    private string _statusBadge;
    private string _syncDetail;

    public ActiveOutputViewModel(
        OutputPipelineStatus status,
        SharingSession session,
        Action<ActiveOutputViewModel> openSyncHelper)
    {
        _session = session;
        _openSyncHelper = openSyncHelper;
        DeviceId = status.DeviceId;
        TypeBadge = status.DeviceType switch
        {
            AudioDeviceType.Bluetooth => "BT",
            AudioDeviceType.Wired => "Wired",
            AudioDeviceType.Usb => "USB",
            AudioDeviceType.Speaker => "Speaker",
            _ => "Audio"
        };
        _label = status.Label;
        _volumePercent = (int)Math.Round(status.Volume * 100);
        _isMuted = status.IsMuted;
        _delayMs = status.DelayMs;
        _isConnected = status.IsConnected;
        _statusBadge = status.IsConnected ? "Connected" : "Disconnected (waiting)";
        _syncDetail = $"{status.DelayMs} ms";

        ToggleMuteCommand = new RelayCommand(() => IsMuted = !IsMuted);
        OpenSyncHelperCommand = new RelayCommand(() => _openSyncHelper(this));
        NudgeMinus10Command = new RelayCommand(() => DelayMs = AudioConfig.ClampDelayMs(DelayMs - AudioConfig.DelayStepMs));
        NudgePlus10Command = new RelayCommand(() => DelayMs = AudioConfig.ClampDelayMs(DelayMs + AudioConfig.DelayStepMs));
    }

    public string DeviceId { get; }
    public string TypeBadge { get; }
    public RelayCommand ToggleMuteCommand { get; }
    public RelayCommand OpenSyncHelperCommand { get; }
    public RelayCommand NudgeMinus10Command { get; }
    public RelayCommand NudgePlus10Command { get; }

    public string Label { get => _label; private set => SetProperty(ref _label, value); }
    public string VolumeAccessibleName => $"Volume, {Label}";
    public string SyncAccessibleName => $"Sync, {Label}";
    public string MuteButtonText => IsMuted ? "Unmute" : "Mute";
    public string StatusBadge { get => _statusBadge; private set => SetProperty(ref _statusBadge, value); }
    public string SyncDetail { get => _syncDetail; private set => SetProperty(ref _syncDetail, value); }
    public bool IsConnected { get => _isConnected; private set => SetProperty(ref _isConnected, value); }

    public int VolumePercent
    {
        get => _volumePercent;
        set
        {
            int clamped = Math.Clamp(value, 0, 100);
            if (SetProperty(ref _volumePercent, clamped))
            {
                _session.SetOutputVolume(DeviceId, clamped / 100f);
            }
        }
    }

    public bool IsMuted
    {
        get => _isMuted;
        set
        {
            if (SetProperty(ref _isMuted, value))
            {
                OnPropertyChanged(nameof(MuteButtonText));
                _session.SetOutputMuted(DeviceId, value);
            }
        }
    }

    public int DelayMs
    {
        get => _delayMs;
        set
        {
            int clamped = AudioConfig.ClampDelayMs(value);
            if (SetProperty(ref _delayMs, clamped))
            {
                SyncDetail = $"{clamped} ms";
                _session.SetOutputDelay(DeviceId, clamped);
            }
        }
    }

    public void UpdateFromStatus(OutputPipelineStatus status)
    {
        Label = status.Label;
        IsConnected = status.IsConnected;
        StatusBadge = status.IsConnected ? "Connected" : "Disconnected (waiting)";

        int vol = (int)Math.Round(status.Volume * 100);
        if (_volumePercent != vol)
        {
            _volumePercent = vol;
            OnPropertyChanged(nameof(VolumePercent));
        }

        if (_isMuted != status.IsMuted)
        {
            _isMuted = status.IsMuted;
            OnPropertyChanged(nameof(IsMuted));
            OnPropertyChanged(nameof(MuteButtonText));
        }

        if (_delayMs != status.DelayMs)
        {
            _delayMs = status.DelayMs;
            OnPropertyChanged(nameof(DelayMs));
            SyncDetail = $"{status.DelayMs} ms";
        }
    }
}

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly IDeviceService _deviceService;
    private readonly SharingSession _session;
    private readonly IListenAlongHost _listenAlongHost;
    private readonly IProfileStore _profileStore;
    private readonly Dispatcher _dispatcher;
    private readonly HashSet<string> _selectedIds = new(StringComparer.Ordinal);

    private AudioDeviceInfo? _anchorDevice;
    private SessionState _sessionState = SessionState.Idle;
    private string _statusText = "Ready to share";
    private string? _warningMessage;
    private string? _warningActionLabel;
    private bool _warningDismissed;
    private bool _isTestClickActive;
    private bool _hasSingleOutput;
    private string _currentThemeId = ThemeManager.DefaultPaletteId;
    private string _currentThemeName = "Obsidian Indigo";
    private MediaBrush _currentThemeSwatch = ThemeManager.CreateFrozenBrush("#6366F1");
    private bool _isThemePickerOpen;
    private bool _isTransitioning;
    private bool _isStartupLoading = true;
    private string _loaderCaption = "Scanning audio outputs...";

    private bool _isSyncHelperOpen;
    private ActiveOutputViewModel? _syncHelperTarget;

    private bool _isListenAlongOpen;
    private bool _isListenAlongOn;
    private string? _joinUrl;
    private BitmapSource? _qrImage;
    private string _listenAlongCountText = "Listening (0 of 3)";

    public MainViewModel(
        IDeviceService deviceService,
        SharingSession session,
        IListenAlongHost listenAlongHost,
        IProfileStore profileStore,
        Dispatcher dispatcher)
    {
        _deviceService = deviceService;
        _session = session;
        _listenAlongHost = listenAlongHost;
        _profileStore = profileStore;
        _dispatcher = dispatcher;

        StartStopCommand = new RelayCommand(ToggleSharing, CanToggleSharing);
        OpenSoundSettingsCommand = new RelayCommand(() => OpenWindowsSettings("ms-settings:sound"));
        OpenBluetoothSettingsCommand = new RelayCommand(() => OpenWindowsSettings("ms-settings:bluetooth"));
        ToggleTestClickCommand = new RelayCommand(ToggleTestClick);
        CloseSyncHelperCommand = new RelayCommand(CloseActiveModal);
        AdjustSyncDelayCommand = new RelayCommand(AdjustSyncDelay);
        SaveSyncHelperCommand = new RelayCommand(SaveSyncHelper);
        ResetSyncHelperCommand = new RelayCommand(ResetSyncHelper);
        ToggleListenAlongPanelCommand = new RelayCommand(() => IsListenAlongOpen = !IsListenAlongOpen);
        ToggleListenAlongHostCommand = new RelayCommand(ToggleListenAlongHost);
        ApproveListenerCommand = new RelayCommand(ApproveListener);
        DenyListenerCommand = new RelayCommand(id => { if (id is string s) _listenAlongHost.DenyListener(s); });
        RemoveListenerCommand = new RelayCommand(id => { if (id is string s) _listenAlongHost.RemoveListener(s); });
        CopyJoinUrlCommand = new RelayCommand(CopyJoinUrl);
        AllowFirewallCommand = new RelayCommand(AllowListenAlongFirewall);
        OpenJoinUrlInBrowserCommand = new RelayCommand(OpenJoinUrlInBrowser);
        ToggleThemeCommand = new RelayCommand(CycleNextTheme);
        ToggleThemePickerCommand = new RelayCommand(() => IsThemePickerOpen = !IsThemePickerOpen);
        SelectThemeCommand = new RelayCommand(id => { if (id is string s) ApplyThemePalette(s, persist: true); });
        CloseThemePickerCommand = new RelayCommand(() => IsThemePickerOpen = false);
        WarningActionCommand = new RelayCommand(HandleWarningAction);
        RefreshDevicesCommand = new RelayCommand(RefreshDevices);
        NudgeOutputDelayCommand = new RelayCommand(NudgeOutputDelay);

        foreach (ThemePaletteDefinition p in ThemeManager.Palettes)
        {
            AvailableThemes.Add(new ThemeOptionViewModel(p, string.Equals(p.Id, _currentThemeId, StringComparison.Ordinal)));
        }
        ProfilesDocument savedDoc = _profileStore.Load();
        ApplyThemePalette(savedDoc.ThemeId ?? ThemeManager.DefaultPaletteId, persist: false);

        _deviceService.DevicesChanged += (_, _) => RunOnUi(RefreshDevices);
        _deviceService.DefaultDeviceChanged += (_, _) => RunOnUi(RefreshDevices);
        _session.SnapshotChanged += (_, snap) => RunOnUi(() => ApplySnapshot(snap));
        _listenAlongHost.StateChanged += (_, _) => RunOnUi(RefreshListenAlongState);

        RefreshDevices();
        ApplySnapshot(_session.GetSnapshot());
        RefreshListenAlongState();
    }

    public async void NotifyWindowLoaded()
    {
        if (!IsStartupLoading) return;
        LoaderCaption = "Initializing WASAPI engine...";
        await Task.Delay(700);
        RunOnUi(() => LoaderCaption = "Scanning audio outputs...");
        await Task.Delay(700);
        RunOnUi(() =>
        {
            IsStartupLoading = false;
        });
    }

    public ObservableCollection<SelectableDeviceViewModel> AvailableTargets { get; } = [];
    public ObservableCollection<ActiveOutputViewModel> ActiveOutputs { get; } = [];
    public ObservableCollection<ListenerRequest> PendingListeners { get; } = [];
    public ObservableCollection<ConnectedListener> ConnectedListeners { get; } = [];
    public ObservableCollection<ThemeOptionViewModel> AvailableThemes { get; } = [];

    public RelayCommand StartStopCommand { get; }
    public RelayCommand OpenSoundSettingsCommand { get; }
    public RelayCommand OpenBluetoothSettingsCommand { get; }
    public RelayCommand ToggleTestClickCommand { get; }
    public RelayCommand CloseSyncHelperCommand { get; }
    public RelayCommand AdjustSyncDelayCommand { get; }
    public RelayCommand SaveSyncHelperCommand { get; }
    public RelayCommand ResetSyncHelperCommand { get; }
    public RelayCommand ToggleListenAlongPanelCommand { get; }
    public RelayCommand ToggleListenAlongHostCommand { get; }
    public RelayCommand ApproveListenerCommand { get; }
    public RelayCommand DenyListenerCommand { get; }
    public RelayCommand RemoveListenerCommand { get; }
    public RelayCommand CopyJoinUrlCommand { get; }
    public RelayCommand AllowFirewallCommand { get; }
    public RelayCommand OpenJoinUrlInBrowserCommand { get; }
    public RelayCommand ToggleThemeCommand { get; }
    public RelayCommand ToggleThemePickerCommand { get; }
    public RelayCommand SelectThemeCommand { get; }
    public RelayCommand CloseThemePickerCommand { get; }
    public RelayCommand WarningActionCommand { get; }
    public RelayCommand RefreshDevicesCommand { get; }
    public RelayCommand NudgeOutputDelayCommand { get; }

    public string AppVersion => "v0.2.0";
    public string WindowTitle => $"EarShare {AppVersion}";
    public string AnchorName => _anchorDevice?.FriendlyName ?? "No default output found";
    public string AnchorBadge => _anchorDevice?.TypeBadge ?? "Audio";
    public bool IsIdle => _sessionState == SessionState.Idle;
    public bool IsSharingOrDegraded => _sessionState != SessionState.Idle;
    public bool IsDegraded => _sessionState == SessionState.Degraded;
    public string PrimaryButtonText => IsSharingOrDegraded ? "Stop sharing" : "Start sharing";
    public string TestClickButtonText => IsTestClickActive ? "Stop click" : "Test click";
    public string ListenAlongToggleText => IsListenAlongOn ? "ON" : "OFF";
    public string CurrentThemeName { get => _currentThemeName; private set => SetProperty(ref _currentThemeName, value); }
    public MediaBrush CurrentThemeSwatch { get => _currentThemeSwatch; private set => SetProperty(ref _currentThemeSwatch, value); }
    public bool IsThemePickerOpen { get => _isThemePickerOpen; set => SetProperty(ref _isThemePickerOpen, value); }
    public string SelectedCountBadge => $"{_selectedIds.Count} of {AudioConfig.MaxExtraOutputs} selected";

    public bool IsStartupLoading
    {
        get => _isStartupLoading;
        private set
        {
            if (SetProperty(ref _isStartupLoading, value))
            {
                OnPropertyChanged(nameof(IsLoaderOverlayVisible));
                OnPropertyChanged(nameof(LogoAnimationMode));
            }
        }
    }

    public bool IsTransitioning
    {
        get => _isTransitioning;
        private set
        {
            if (SetProperty(ref _isTransitioning, value))
            {
                OnPropertyChanged(nameof(IsLoaderOverlayVisible));
                OnPropertyChanged(nameof(LogoAnimationMode));
            }
        }
    }

    public bool IsLoaderOverlayVisible => _isStartupLoading || _isTransitioning;
    public string LoaderCaption { get => _loaderCaption; private set => SetProperty(ref _loaderCaption, value); }

    public string LogoAnimationMode =>
        IsLoaderOverlayVisible ? "Loading" :
        IsSharingOrDegraded ? "Sharing" :
        "Idle";

    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }
    public string? WarningMessage { get => _warningMessage; private set => SetProperty(ref _warningMessage, value); }
    public string? WarningActionLabel { get => _warningActionLabel; private set => SetProperty(ref _warningActionLabel, value); }
    public bool HasSingleOutput { get => _hasSingleOutput; private set => SetProperty(ref _hasSingleOutput, value); }
    public bool IsTestClickActive
    {
        get => _isTestClickActive;
        private set
        {
            if (SetProperty(ref _isTestClickActive, value))
                OnPropertyChanged(nameof(TestClickButtonText));
        }
    }

    public bool IsDarkTheme => ThemeManager.GetPalette(_currentThemeId).IsDark;

    public bool IsSyncHelperOpen { get => _isSyncHelperOpen; set => SetProperty(ref _isSyncHelperOpen, value); }
    public ActiveOutputViewModel? SyncHelperTarget { get => _syncHelperTarget; private set => SetProperty(ref _syncHelperTarget, value); }

    public bool IsListenAlongOpen { get => _isListenAlongOpen; set => SetProperty(ref _isListenAlongOpen, value); }
    public bool IsListenAlongOn
    {
        get => _isListenAlongOn;
        private set
        {
            if (SetProperty(ref _isListenAlongOn, value))
                OnPropertyChanged(nameof(ListenAlongToggleText));
        }
    }
    public string? JoinUrl { get => _joinUrl; private set => SetProperty(ref _joinUrl, value); }
    public BitmapSource? QrImage { get => _qrImage; private set => SetProperty(ref _qrImage, value); }
    public string ListenAlongCountText { get => _listenAlongCountText; private set => SetProperty(ref _listenAlongCountText, value); }

    public void RefreshDevices()
    {
        AudioDeviceInfo? anchor = _deviceService.GetDefaultRenderDevice();
        IReadOnlyList<AudioDeviceInfo> all = _deviceService.GetActiveRenderDevices();

        _anchorDevice = anchor;
        OnPropertyChanged(nameof(AnchorName));
        OnPropertyChanged(nameof(AnchorBadge));

        List<AudioDeviceInfo> others = anchor is null
            ? []
            : all.Where(d => !string.Equals(d.Id, anchor.Id, StringComparison.Ordinal)).ToList();

        HasSingleOutput = others.Count == 0;

        // Auto-select first extra output if user hasn't picked anything yet and only 1 extra exists.
        if (_selectedIds.Count == 0 && others.Count == 1)
        {
            _selectedIds.Add(others[0].Id);
        }

        AvailableTargets.Clear();
        foreach (AudioDeviceInfo dev in others)
        {
            bool selected = _selectedIds.Contains(dev.Id);
            AvailableTargets.Add(new SelectableDeviceViewModel(dev, selected, () => OnDeviceCheckboxToggled(dev.Id)));
        }

        UpdateIdleAdvice();
        OnPropertyChanged(nameof(SelectedCountBadge));
        StartStopCommand.RaiseCanExecuteChanged();
    }

    private void OnDeviceCheckboxToggled(string deviceId)
    {
        SelectableDeviceViewModel? vm = AvailableTargets.FirstOrDefault(x => x.Id == deviceId);
        if (vm is null) return;

        if (vm.IsSelected)
        {
            if (_selectedIds.Count >= AudioConfig.MaxExtraOutputs)
            {
                vm.IsSelected = false;
                WarningMessage = $"You can share with up to {AudioConfig.MaxExtraOutputs} extra outputs at once.";
                WarningActionLabel = "Dismiss";
                return;
            }
            _selectedIds.Add(deviceId);
        }
        else
        {
            _selectedIds.Remove(deviceId);
        }

        _warningDismissed = false;
        UpdateIdleAdvice();
        OnPropertyChanged(nameof(SelectedCountBadge));
        StartStopCommand.RaiseCanExecuteChanged();
    }

    private void UpdateIdleAdvice()
    {
        if (!IsIdle) return;

        if (HasSingleOutput)
        {
            WarningMessage = "Connect a second pair of earphones to start sharing.";
            WarningActionLabel = "Open Bluetooth settings";
            return;
        }

        if (_anchorDevice is { DeviceType: AudioDeviceType.Wired } &&
            AvailableTargets.Any(t => t.IsSelected && t.Info.DeviceType == AudioDeviceType.Bluetooth))
        {
            WarningMessage = "For better sync, make the Bluetooth device your main output.";
            WarningActionLabel = "Open Sound settings";
            return;
        }

        WarningMessage = null;
        WarningActionLabel = null;
    }

    private bool CanToggleSharing()
    {
        if (IsSharingOrDegraded) return !_isTransitioning;
        return !_isTransitioning && _anchorDevice is not null && (AvailableTargets.Any(t => t.IsSelected) || IsListenAlongOn);
    }

    private async void ToggleSharing()
    {
        if (IsTransitioning) return;
        IsTransitioning = true;
        StartStopCommand.RaiseCanExecuteChanged();

        try
        {
            if (IsSharingOrDegraded || _session.State != SessionState.Idle)
            {
                LoaderCaption = "Stopping audio streams cleanly...";
                StatusText = "Stopping sharing...";
                await Task.Run(() => _session.Stop());
                return;
            }

            _warningDismissed = false;
            List<string> selected = AvailableTargets.Where(t => t.IsSelected).Select(t => t.Id).ToList();
            LoaderCaption = "Starting audio pipelines...";
            StatusText = "Starting sharing...";
            await Task.Run(() => _session.Start(selected));
        }
        finally
        {
            IsTransitioning = false;
            ApplySnapshot(_session.GetSnapshot());
            StartStopCommand.RaiseCanExecuteChanged();
        }
    }

    private void ApplySnapshot(SessionSnapshot snapshot)
    {
        _sessionState = snapshot.State;
        _anchorDevice = snapshot.AnchorDevice;
        StatusText = snapshot.StatusText;
        IsTestClickActive = snapshot.IsTestClickActive;

        OnPropertyChanged(nameof(AnchorName));
        OnPropertyChanged(nameof(AnchorBadge));
        OnPropertyChanged(nameof(IsIdle));
        OnPropertyChanged(nameof(IsSharingOrDegraded));
        OnPropertyChanged(nameof(IsDegraded));
        OnPropertyChanged(nameof(PrimaryButtonText));
        OnPropertyChanged(nameof(LogoAnimationMode));

        if (snapshot.State == SessionState.Idle)
        {
            ActiveOutputs.Clear();
            IsSyncHelperOpen = false;
            SyncHelperTarget = null;
            UpdateIdleAdvice();
            if (!string.IsNullOrEmpty(snapshot.WarningMessage))
            {
                WarningMessage = snapshot.WarningMessage;
                WarningActionLabel = snapshot.WarningActionLabel;
            }
        }
        else
        {
            SyncActiveOutputs(snapshot.Outputs);
            if (!_warningDismissed)
            {
                WarningMessage = snapshot.WarningMessage;
                WarningActionLabel = snapshot.WarningActionLabel;
            }
        }

        StartStopCommand.RaiseCanExecuteChanged();
    }

    private void SyncActiveOutputs(IReadOnlyList<OutputPipelineStatus> statuses)
    {
        var incomingIds = statuses.Select(s => s.DeviceId).ToHashSet(StringComparer.Ordinal);
        for (int i = ActiveOutputs.Count - 1; i >= 0; i--)
        {
            if (!incomingIds.Contains(ActiveOutputs[i].DeviceId))
                ActiveOutputs.RemoveAt(i);
        }

        foreach (OutputPipelineStatus status in statuses)
        {
            ActiveOutputViewModel? existing = ActiveOutputs.FirstOrDefault(o => o.DeviceId == status.DeviceId);
            if (existing is not null)
            {
                existing.UpdateFromStatus(status);
            }
            else
            {
                ActiveOutputs.Add(new ActiveOutputViewModel(status, _session, OpenSyncHelperFor));
            }
        }
    }

    private void OpenSyncHelperFor(ActiveOutputViewModel output)
    {
        SyncHelperTarget = output;
        IsSyncHelperOpen = true;
    }

    private void ToggleTestClick()
    {
        if (IsTestClickActive) _session.StopTestClick();
        else _session.StartTestClick();
    }

    private void AdjustSyncDelay(object? param)
    {
        if (SyncHelperTarget is null) return;
        if (int.TryParse(param?.ToString(), out int delta))
        {
            SyncHelperTarget.DelayMs = AudioConfig.ClampDelayMs(SyncHelperTarget.DelayMs + delta);
        }
    }

    private void NudgeOutputDelay(object? param)
    {
        if (param is object[] args && args.Length == 2 && args[0] is ActiveOutputViewModel target && int.TryParse(args[1]?.ToString(), out int delta))
        {
            target.DelayMs = AudioConfig.ClampDelayMs(target.DelayMs + delta);
        }
    }

    private void SaveSyncHelper()
    {
        if (SyncHelperTarget is not null)
        {
            _session.SaveOutputProfile(SyncHelperTarget.DeviceId);
        }
        if (IsTestClickActive)
        {
            _session.StopTestClick();
        }
        IsSyncHelperOpen = false;
    }

    private void ResetSyncHelper()
    {
        if (SyncHelperTarget is not null)
        {
            SyncHelperTarget.DelayMs = 0;
        }
    }

    private async void ToggleListenAlongHost()
    {
        if (_listenAlongHost.IsRunning)
        {
            await Task.Run(() =>
            {
                _listenAlongHost.Stop();
                // If session was capturing only for Listen Along (0 local outputs), stop capture cleanly.
                if (_session.State != SessionState.Idle && _session.GetSnapshot().Outputs.Count == 0)
                {
                    _session.Stop();
                }
            });
            RefreshListenAlongState();
            StartStopCommand.RaiseCanExecuteChanged();
            return;
        }

        try
        {
            await Task.Run(() => _listenAlongHost.Start(Environment.MachineName));

            // Automatically start loopback capture if idle so Listen Along works even without a second Windows earphone.
            if (_session.State == SessionState.Idle && _anchorDevice is not null)
            {
                List<string> selected = AvailableTargets.Where(t => t.IsSelected).Select(t => t.Id).ToList();
                await Task.Run(() => _session.Start(selected));
            }
        }
        catch (Exception ex)
        {
            WarningMessage = $"Could not start Listen Along: {ex.Message}. Check Windows Firewall or try a phone hotspot.";
            WarningActionLabel = "Dismiss";
        }

        RefreshListenAlongState();
        StartStopCommand.RaiseCanExecuteChanged();
    }

    private async void ApproveListener(object? param)
    {
        if (param is not string listenerId) return;
        _listenAlongHost.ApproveListener(listenerId);

        // Ensure loopback audio capture is running once a phone listener is approved.
        if (_session.State == SessionState.Idle && _anchorDevice is not null)
        {
            List<string> selected = AvailableTargets.Where(t => t.IsSelected).Select(t => t.Id).ToList();
            await Task.Run(() => _session.Start(selected));
        }

        RefreshListenAlongState();
    }

    private void AllowListenAlongFirewall()
    {
        try
        {
            int port = AudioConfig.ListenAlongDefaultPort;
            if (!string.IsNullOrEmpty(JoinUrl) && Uri.TryCreate(JoinUrl, UriKind.Absolute, out Uri? uri))
                port = uri.Port;

            string args = $"advfirewall firewall delete rule name=\"EarShare Listen Along\" & " +
                          $"netsh advfirewall firewall add rule name=\"EarShare Listen Along\" dir=in action=allow protocol=TCP localport={port} profile=any";

            Process.Start(new ProcessStartInfo("cmd.exe", $"/c netsh {args}")
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden
            });
        }
        catch
        {
            WarningMessage = "Firewall permission was cancelled. If your phone cannot connect, allow port 47890 in Windows Defender Firewall or use a phone hotspot.";
            WarningActionLabel = "Dismiss";
        }
    }

    private void OpenJoinUrlInBrowser()
    {
        if (string.IsNullOrEmpty(JoinUrl)) return;
        try
        {
            Process.Start(new ProcessStartInfo(JoinUrl) { UseShellExecute = true });
        }
        catch
        {
            // Ignore browser launch error.
        }
    }

    private void RefreshListenAlongState()
    {
        IsListenAlongOn = _listenAlongHost.IsRunning;
        JoinUrl = _listenAlongHost.JoinUrl;

        if (!string.IsNullOrEmpty(JoinUrl))
        {
            try { QrImage = QrRenderer.RenderToBitmap(JoinUrl); }
            catch { QrImage = null; }
        }
        else
        {
            QrImage = null;
        }

        PendingListeners.Clear();
        foreach (ListenerRequest req in _listenAlongHost.PendingRequests)
            PendingListeners.Add(req);

        ConnectedListeners.Clear();
        foreach (ConnectedListener conn in _listenAlongHost.ConnectedListeners)
            ConnectedListeners.Add(conn);

        ListenAlongCountText = $"Listening ({ConnectedListeners.Count} of {AudioConfig.ListenAlongMaxListeners})";
    }

    private void CopyJoinUrl()
    {
        if (!string.IsNullOrEmpty(JoinUrl))
        {
            System.Windows.Clipboard.SetText(JoinUrl);
        }
    }

    private void CloseActiveModal()
    {
        if (IsSyncHelperOpen) IsSyncHelperOpen = false;
        if (IsThemePickerOpen) IsThemePickerOpen = false;
    }

    private void CycleNextTheme()
    {
        int idx = 0;
        for (int i = 0; i < ThemeManager.Palettes.Count; i++)
        {
            if (string.Equals(ThemeManager.Palettes[i].Id, _currentThemeId, StringComparison.Ordinal))
            {
                idx = (i + 1) % ThemeManager.Palettes.Count;
                break;
            }
        }
        ApplyThemePalette(ThemeManager.Palettes[idx].Id, persist: true);
    }

    private void ApplyThemePalette(string paletteId, bool persist)
    {
        ThemePaletteDefinition applied = ThemeManager.ApplyTheme(paletteId);
        _currentThemeId = applied.Id;
        CurrentThemeName = applied.Name;
        CurrentThemeSwatch = ThemeManager.CreateFrozenBrush(applied.Orb1);
        OnPropertyChanged(nameof(IsDarkTheme));

        foreach (ThemeOptionViewModel item in AvailableThemes)
        {
            item.IsSelected = string.Equals(item.Id, applied.Id, StringComparison.Ordinal);
        }

        if (persist)
        {
            IsThemePickerOpen = false;
            try
            {
                ProfilesDocument doc = _profileStore.Load();
                doc.ThemeId = applied.Id;
                _profileStore.Save(doc);
            }
            catch
            {
                // Non-fatal if profile write fails.
            }
        }
    }

    private void HandleWarningAction()
    {
        switch (WarningActionLabel)
        {
            case "Open Bluetooth settings":
                OpenWindowsSettings("ms-settings:bluetooth");
                break;
            case "Open Sound settings":
                OpenWindowsSettings("ms-settings:sound");
                break;
            case "Help":
                System.Windows.MessageBox.Show(
                    "Some protected video or music apps block Windows loopback capture.\n\n" +
                    "Try playing the video in a standard browser tab, VLC, or another media player. EarShare never bypasses DRM.",
                    "EarShare — Audio Help",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                break;
            default:
                _warningDismissed = true;
                WarningMessage = null;
                WarningActionLabel = null;
                break;
        }
    }

    private static void OpenWindowsSettings(string uri)
    {
        try
        {
            Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true });
        }
        catch
        {
            // Fallback to classic sound control panel if ms-settings fails.
            if (uri == "ms-settings:sound")
            {
                try { Process.Start(new ProcessStartInfo("mmsys.cpl") { UseShellExecute = true }); } catch { }
            }
        }
    }

    private void RunOnUi(Action action)
    {
        if (_dispatcher.CheckAccess()) action();
        else _dispatcher.BeginInvoke(action);
    }

    public void Dispose()
    {
        _session.Dispose();
        _listenAlongHost.Dispose();
        _deviceService.Dispose();
    }
}
