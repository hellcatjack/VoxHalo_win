using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using TranslatePccs.App.Audio;
using TranslatePccs.App.Core;
using TranslatePccs.App.Display;
using TranslatePccs.App.Session;
using TranslatePccs.App.Settings;

namespace TranslatePccs.App.ViewModels;

public sealed class OperatorViewModel : INotifyPropertyChanged
{
    private readonly SubtitleSessionCoordinator _coordinator;
    private readonly SettingsStore _settingsStore;
    private bool _isRunning;
    private string _status = "Ready";

    public OperatorViewModel(
        SubtitleSessionCoordinator coordinator,
        SettingsStore settingsStore,
        IAudioCaptureService audio,
        MonitorService monitors)
    {
        _coordinator = coordinator;
        _settingsStore = settingsStore;
        var settings = settingsStore.Load();
        BackendUrl = settings.BackendUrl;
        SelectedDirection = settings.Direction;
        SelectedDisplayMode = settings.DisplayMode;
        AudioDevices = new ObservableCollection<AudioDeviceInfo>(audio.EnumerateInputDevices());
        SelectedAudioDevice = AudioDevices.FirstOrDefault(device => device.Id == settings.PreferredAudioDeviceId)
            ?? NAudioCaptureService.SelectPreferredInput(AudioDevices);
        Monitors = new ObservableCollection<MonitorInfo>(monitors.GetMonitors());
        SelectedMonitor = Monitors.FirstOrDefault(monitor => monitor.DeviceName == settings.PreferredMonitorDeviceName)
            ?? Monitors.FirstOrDefault(monitor => monitor.IsPrimary)
            ?? Monitors.FirstOrDefault();
        StartCommand = new AsyncRelayCommand(StartAsync, () => !IsRunning);
        StopCommand = new AsyncRelayCommand(StopAsync, () => IsRunning);
        _coordinator.StatusChanged += (_, status) => Status = status;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<AudioDeviceInfo> AudioDevices { get; }

    public ObservableCollection<MonitorInfo> Monitors { get; }

    public IReadOnlyList<TranslationDirection> Directions { get; } = [TranslationDirection.ChineseToEnglish, TranslationDirection.EnglishToChinese];

    public IReadOnlyList<DisplayMode> DisplayModes { get; } = [DisplayMode.FullScreen, DisplayMode.Overlay];

    public ICommand StartCommand { get; }

    public ICommand StopCommand { get; }

    public bool CanEditSessionSettings => !IsRunning;

    public string BackendUrl { get; set; }

    public TranslationDirection SelectedDirection { get; set; }

    public DisplayMode SelectedDisplayMode { get; set; }

    public AudioDeviceInfo? SelectedAudioDevice { get; set; }

    public MonitorInfo? SelectedMonitor { get; set; }

    public bool IsRunning
    {
        get => _isRunning;
        private set
        {
            _isRunning = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanEditSessionSettings));
        }
    }

    public string Status
    {
        get => _status;
        private set
        {
            _status = value;
            OnPropertyChanged();
        }
    }

    private async Task StartAsync()
    {
        if (SelectedAudioDevice is null)
        {
            Status = "Select an audio device.";
            return;
        }

        IsRunning = true;
        await _coordinator.StartAsync(new Uri(BackendUrl), SelectedDirection, SelectedAudioDevice, CancellationToken.None);
        _settingsStore.Save(new AppSettings(BackendUrl, SelectedDirection, SelectedAudioDevice.Id, SelectedMonitor?.DeviceName, SelectedDisplayMode));
        RaiseCommandStates();
    }

    private async Task StopAsync()
    {
        await _coordinator.StopAsync();
        IsRunning = false;
        RaiseCommandStates();
    }

    private void RaiseCommandStates()
    {
        ((AsyncRelayCommand)StartCommand).RaiseCanExecuteChanged();
        ((AsyncRelayCommand)StopCommand).RaiseCanExecuteChanged();
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
