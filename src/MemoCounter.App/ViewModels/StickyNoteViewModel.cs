using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using MemoCounter.Core.Models;

namespace MemoCounter.App.ViewModels;

public partial class StickyNoteViewModel : ObservableObject,
    IRecipient<CounterUpdatedMessage>,
    IRecipient<AppSettingsChangedMessage>
{
    public StickyNoteViewModel(CounterCardViewModel counter, double initialOpacity = 0.96)
    {
        Counter = counter ?? throw new ArgumentNullException(nameof(counter));
        _alwaysOnTop = counter.IsAlwaysOnTop;
        _opacity = initialOpacity;

        ToggleDrawerCommand = new RelayCommand(() => IsDrawerExpanded = !IsDrawerExpanded);
        ToggleAlwaysOnTopCommand = new AsyncRelayCommand(ToggleAlwaysOnTopAsync);
        SetColorThemeCommand = new RelayCommand<StickerColorTheme>(theme => Counter.ColorTheme = theme);
        CloseStickerCommand = new AsyncRelayCommand(CloseStickerAsync);

        WeakReferenceMessenger.Default.RegisterAll(this);
    }

    public CounterCardViewModel Counter { get; }

    public CounterCardViewModel Card => Counter;

    private bool _isDrawerExpanded;
    public bool IsDrawerExpanded
    {
        get => _isDrawerExpanded;
        set => SetProperty(ref _isDrawerExpanded, value);
    }

    private int _selectedTabIndex;
    public int SelectedTabIndex
    {
        get => _selectedTabIndex;
        set => SetProperty(ref _selectedTabIndex, value);
    }

    private bool _alwaysOnTop;
    public bool AlwaysOnTop
    {
        get => _alwaysOnTop;
        set
        {
            if (SetProperty(ref _alwaysOnTop, value))
            {
                Counter.IsAlwaysOnTop = value;
            }
        }
    }

    private double _opacity = 0.96;
    public double Opacity
    {
        get => _opacity;
        set => SetProperty(ref _opacity, Math.Clamp(value, 0.4, 1.0));
    }

    public IRelayCommand ToggleDrawerCommand { get; }
    public IAsyncRelayCommand ToggleAlwaysOnTopCommand { get; }
    public IRelayCommand<StickerColorTheme> SetColorThemeCommand { get; }
    public IAsyncRelayCommand CloseStickerCommand { get; }

    private async Task ToggleAlwaysOnTopAsync()
    {
        await Counter.ToggleAlwaysOnTopAsync();
        AlwaysOnTop = Counter.IsAlwaysOnTop;
    }

    private async Task CloseStickerAsync()
    {
        Counter.IsStickyWindowOpen = false;
        await Counter.SaveMetadataAsync();
        WeakReferenceMessenger.Default.Send(new CloseStickyNoteMessage(Counter.Id));
    }

    public void Receive(CounterUpdatedMessage message)
    {
        if (message.Value.Id == Counter.Id)
        {
            Counter.SyncFromModel(message.Value);
            if (_alwaysOnTop != Counter.IsAlwaysOnTop)
            {
                _alwaysOnTop = Counter.IsAlwaysOnTop;
                OnPropertyChanged(nameof(AlwaysOnTop));
            }
        }
    }

    public void Receive(AppSettingsChangedMessage message)
    {
        Opacity = message.Value.StickyNoteOpacity;
    }
}
