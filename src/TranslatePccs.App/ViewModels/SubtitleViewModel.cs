using System.ComponentModel;
using System.Runtime.CompilerServices;
using TranslatePccs.App.Core;

namespace TranslatePccs.App.ViewModels;

public sealed class SubtitleViewModel : INotifyPropertyChanged
{
    private SubtitleDisplayModel _display = SubtitleDisplayModel.Empty(TranslationDirection.ChineseToEnglish);

    public event PropertyChangedEventHandler? PropertyChanged;

    public string PrimaryText => _display.PrimaryText;

    public string ReferenceText => _display.ReferenceText;

    public void Update(SubtitleDisplayModel display)
    {
        _display = display;
        OnPropertyChanged(nameof(PrimaryText));
        OnPropertyChanged(nameof(ReferenceText));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
