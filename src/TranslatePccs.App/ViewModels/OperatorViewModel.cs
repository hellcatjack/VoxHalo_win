using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using TranslatePccs.App.Audio;
using TranslatePccs.App.Core;
using TranslatePccs.App.Display;
using TranslatePccs.App.Protocol;
using TranslatePccs.App.Session;
using TranslatePccs.App.Settings;

namespace TranslatePccs.App.ViewModels;

public sealed class OperatorViewModel : INotifyPropertyChanged
{
    private static readonly IReadOnlyList<SubtitleColorOption> SharedSubtitleColorOptions =
    [
        new("White", "#FFFFFF"),
        new("Soft White", "#F4F4F4"),
        new("Warm Yellow", "#FFD966"),
        new("Cyan", "#8FE8FF"),
        new("Soft Green", "#B7F7C4"),
        new("Pink", "#FFB3D1")
    ];

    private readonly SubtitleSessionCoordinator _coordinator;
    private readonly SettingsStore _settingsStore;
    private bool _isRunning;
    private string _status = "Ready";
    private string _hotwordsText;
    private DisplayMode _selectedDisplayMode;
    private MonitorInfo? _selectedMonitor;
    private double _topTranslationAreaHeight;
    private double _topTranslationFontSize;
    private double _topTranslationTopOffset;
    private SubtitleColorOption _selectedTopTranslationColorOption;
    private double _recognitionSubtitleAreaHeight;
    private double _recognitionSubtitleFontSize;
    private double _recognitionSubtitleBottomOffset;
    private SubtitleColorOption _selectedRecognitionSubtitleColorOption;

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
        _hotwordsText = AppSettings.NormalizeAsrContextTermsText(settings.AsrContextTermsText);
        AuthUsername = FirstNonBlank(Environment.GetEnvironmentVariable("VOXBRIDGE_AUTH_USERNAME"), settings.AuthUsername);
        AuthPassword = FirstNonBlank(Environment.GetEnvironmentVariable("VOXBRIDGE_AUTH_PASSWORD"));
        SelectedDirection = settings.Direction;
        SelectedDisplayMode = DisplayModes.Contains(settings.DisplayMode)
            ? settings.DisplayMode
            : DisplayMode.Overlay;
        _topTranslationAreaHeight = AppSettings.NormalizeTopTranslationAreaHeight(settings.TopTranslationAreaHeight);
        _topTranslationFontSize = AppSettings.NormalizeTopTranslationFontSize(settings.TopTranslationFontSize);
        _topTranslationTopOffset = AppSettings.NormalizeTopTranslationTopOffset(settings.TopTranslationTopOffset);
        _selectedTopTranslationColorOption = TopTranslationColorOptions.FirstOrDefault(option =>
            option.HexColor.Equals(AppSettings.NormalizeTopTranslationColor(settings.TopTranslationColor), StringComparison.OrdinalIgnoreCase))
            ?? TopTranslationColorOptions[0];
        _recognitionSubtitleAreaHeight = AppSettings.NormalizeRecognitionSubtitleAreaHeight(settings.RecognitionSubtitleAreaHeight);
        _recognitionSubtitleFontSize = AppSettings.NormalizeRecognitionSubtitleFontSize(settings.RecognitionSubtitleFontSize);
        _recognitionSubtitleBottomOffset = AppSettings.NormalizeRecognitionSubtitleBottomOffset(settings.RecognitionSubtitleBottomOffset);
        _selectedRecognitionSubtitleColorOption = SubtitleColorOptions.FirstOrDefault(option =>
            option.HexColor.Equals(AppSettings.NormalizeRecognitionSubtitleColor(settings.RecognitionSubtitleColor), StringComparison.OrdinalIgnoreCase))
            ?? SubtitleColorOptions[0];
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

    public IReadOnlyList<DisplayMode> DisplayModes { get; } = [DisplayMode.Overlay];

    public IReadOnlyList<SubtitleColorOption> SubtitleColorOptions { get; } = SharedSubtitleColorOptions;

    public IReadOnlyList<SubtitleColorOption> TopTranslationColorOptions => SubtitleColorOptions;

    public ICommand StartCommand { get; }

    public ICommand StopCommand { get; }

    public bool CanEditSessionSettings => !IsRunning;

    public string BackendUrl { get; set; }

    public string AuthUsername { get; set; }

    public string AuthPassword { get; set; }

    public string HotwordsText
    {
        get => _hotwordsText;
        set
        {
            var normalized = AppSettings.NormalizeAsrContextTermsText(value);
            if (_hotwordsText == normalized)
            {
                return;
            }

            _hotwordsText = normalized;
            OnPropertyChanged();
            SaveCurrentSettings();
        }
    }

    public TranslationDirection SelectedDirection { get; set; }

    public DisplayMode SelectedDisplayMode
    {
        get => _selectedDisplayMode;
        set
        {
            if (_selectedDisplayMode == value)
            {
                return;
            }

            _selectedDisplayMode = value;
            OnPropertyChanged();
        }
    }

    public AudioDeviceInfo? SelectedAudioDevice { get; set; }

    public double TopTranslationAreaHeight
    {
        get => _topTranslationAreaHeight;
        set
        {
            var normalized = AppSettings.NormalizeTopTranslationAreaHeight(value);
            if (Math.Abs(_topTranslationAreaHeight - normalized) <= 0.001)
            {
                return;
            }

            _topTranslationAreaHeight = normalized;
            OnPropertyChanged();
            SaveCurrentSettings();
        }
    }

    public double TopTranslationFontSize
    {
        get => _topTranslationFontSize;
        set
        {
            var normalized = AppSettings.NormalizeTopTranslationFontSize(value);
            if (Math.Abs(_topTranslationFontSize - normalized) <= 0.001)
            {
                return;
            }

            _topTranslationFontSize = normalized;
            OnPropertyChanged();
            SaveCurrentSettings();
        }
    }

    public double TopTranslationTopOffset
    {
        get => _topTranslationTopOffset;
        set
        {
            var normalized = AppSettings.NormalizeTopTranslationTopOffset(value);
            if (Math.Abs(_topTranslationTopOffset - normalized) <= 0.001)
            {
                return;
            }

            _topTranslationTopOffset = normalized;
            OnPropertyChanged();
            SaveCurrentSettings();
        }
    }

    public SubtitleColorOption SelectedTopTranslationColorOption
    {
        get => _selectedTopTranslationColorOption;
        set
        {
            if (_selectedTopTranslationColorOption == value)
            {
                return;
            }

            _selectedTopTranslationColorOption = value;
            OnPropertyChanged();
            SaveCurrentSettings();
        }
    }

    public double RecognitionSubtitleAreaHeight
    {
        get => _recognitionSubtitleAreaHeight;
        set
        {
            var normalized = AppSettings.NormalizeRecognitionSubtitleAreaHeight(value);
            if (Math.Abs(_recognitionSubtitleAreaHeight - normalized) <= 0.001)
            {
                return;
            }

            _recognitionSubtitleAreaHeight = normalized;
            OnPropertyChanged();
            SaveCurrentSettings();
        }
    }

    public double RecognitionSubtitleFontSize
    {
        get => _recognitionSubtitleFontSize;
        set
        {
            var normalized = AppSettings.NormalizeRecognitionSubtitleFontSize(value);
            if (Math.Abs(_recognitionSubtitleFontSize - normalized) <= 0.001)
            {
                return;
            }

            _recognitionSubtitleFontSize = normalized;
            OnPropertyChanged();
            SaveCurrentSettings();
        }
    }

    public double RecognitionSubtitleBottomOffset
    {
        get => _recognitionSubtitleBottomOffset;
        set
        {
            var normalized = AppSettings.NormalizeRecognitionSubtitleBottomOffset(value);
            if (Math.Abs(_recognitionSubtitleBottomOffset - normalized) <= 0.001)
            {
                return;
            }

            _recognitionSubtitleBottomOffset = normalized;
            OnPropertyChanged();
            SaveCurrentSettings();
        }
    }

    public SubtitleColorOption SelectedRecognitionSubtitleColorOption
    {
        get => _selectedRecognitionSubtitleColorOption;
        set
        {
            if (_selectedRecognitionSubtitleColorOption == value)
            {
                return;
            }

            _selectedRecognitionSubtitleColorOption = value;
            OnPropertyChanged();
            SaveCurrentSettings();
        }
    }

    public MonitorInfo? SelectedMonitor
    {
        get => _selectedMonitor;
        set
        {
            if (EqualityComparer<MonitorInfo?>.Default.Equals(_selectedMonitor, value))
            {
                return;
            }

            _selectedMonitor = value;
            OnPropertyChanged();
        }
    }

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

        if (!Uri.TryCreate(BackendUrl, UriKind.Absolute, out var backendUri))
        {
            Status = "Invalid backend URL.";
            return;
        }

        IReadOnlyList<string> asrContextTerms;
        try
        {
            asrContextTerms = AsrContextTermsParser.Parse(HotwordsText);
        }
        catch (ArgumentException ex)
        {
            Status = ex.Message;
            return;
        }

        IsRunning = true;
        RaiseCommandStates();
        try
        {
            await _coordinator.StartAsync(
                backendUri,
                SelectedDirection,
                SelectedAudioDevice,
                VoxBridgeAuthCredentials.CreateOrNull(AuthUsername, AuthPassword),
                asrContextTerms,
                CancellationToken.None);
            SaveCurrentSettings();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await StopAfterFailedStartAsync();
            IsRunning = false;
            Status = FormatStartFailureMessage(ex);
        }
        finally
        {
            RaiseCommandStates();
        }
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

    private void SaveCurrentSettings()
    {
        _settingsStore.Save(new AppSettings(
            BackendUrl,
            SelectedDirection,
            SelectedAudioDevice?.Id,
            SelectedMonitor?.DeviceName,
            SelectedDisplayMode,
            TopTranslationAreaHeight,
            TopTranslationFontSize,
            TopTranslationTopOffset,
            SelectedTopTranslationColorOption.HexColor,
            AuthUsername,
            "",
            RecognitionSubtitleAreaHeight,
            RecognitionSubtitleFontSize,
            RecognitionSubtitleBottomOffset,
            SelectedRecognitionSubtitleColorOption.HexColor,
            HotwordsText));
    }

    private async Task StopAfterFailedStartAsync()
    {
        try
        {
            await _coordinator.StopAsync();
        }
        catch
        {
            // Preserve the original startup failure for the operator.
        }
    }

    private static string FormatStartFailureMessage(Exception exception)
    {
        if (exception is InvalidOperationException &&
            exception.Message.Contains("authentication failed", StringComparison.OrdinalIgnoreCase))
        {
            return "Authentication failed. Please check username/password.";
        }

        return string.IsNullOrWhiteSpace(exception.Message)
            ? "Start failed."
            : $"Start failed: {exception.Message}";
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private static string FirstNonBlank(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value)) ?? "";
}

public sealed record SubtitleColorOption(string Name, string HexColor);
