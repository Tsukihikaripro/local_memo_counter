using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using MemoCounter.Core.Models;
using MemoCounter.Core.Services;

namespace MemoCounter.App.ViewModels;

public partial class MainViewModel : ObservableObject,
    IRecipient<CounterUpdatedMessage>,
    IRecipient<CounterDeletedMessage>
{
    private readonly CounterService _counterService;
    private readonly ReminderAndResetEngine _reminderEngine;
    private readonly List<CounterCardViewModel> _allCounters = new();
    internal static IReadOnlyList<string> BuiltInFilters { get; } =
        new[] { "All Counters", "Pinned Counters", "Urgent / Due", "Archived" };

    public MainViewModel(CounterService counterService, ReminderAndResetEngine reminderEngine)
    {
        _counterService = counterService ?? throw new ArgumentNullException(nameof(counterService));
        _reminderEngine = reminderEngine ?? throw new ArgumentNullException(nameof(reminderEngine));

        Counters = new ObservableCollection<CounterCardViewModel>();
        Categories = new ObservableCollection<string> { "All" };
        FilterOptions = new ObservableCollection<string>(BuiltInFilters);

        CreateCounterCommand = new AsyncRelayCommand(CreateCounterAsync);
        DeleteCounterCommand = new AsyncRelayCommand<CounterCardViewModel?>(DeleteCounterAsync);
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        DetachAllPinnedCommand = new RelayCommand(DetachAllPinned);
        ClearFiltersCommand = new RelayCommand(ClearFilters);
        ToggleSidebarCommand = new RelayCommand(() => IsSidebarExpanded = !IsSidebarExpanded);

        WeakReferenceMessenger.Default.RegisterAll(this);
    }

    public ObservableCollection<CounterCardViewModel> Counters { get; }

    public ObservableCollection<string> Categories { get; }

    public ObservableCollection<string> FilterOptions { get; }

    public Func<string, Task<bool>> ConfirmDeleteAsync { get; set; } = _ => Task.FromResult(false);

    private bool _isSidebarExpanded = true;
    public bool IsSidebarExpanded
    {
        get => _isSidebarExpanded;
        set => SetProperty(ref _isSidebarExpanded, value);
    }

    private string _selectedFilterOption = "All Counters";
    public string SelectedFilterOption
    {
        get => _selectedFilterOption;
        set
        {
            var val = string.IsNullOrWhiteSpace(value) ? "All Counters" : value.Trim();
            _selectedFilterOption = val;
            switch (val)
            {
                case "All Counters":
                case "All":
                    _selectedCategory = "All";
                    _navigationFilter = "All";
                    IsSettingsSelected = false;
                    break;
                case "Pinned":
                case "Pinned Counters":
                    _selectedCategory = "All";
                    _navigationFilter = "Pinned";
                    IsSettingsSelected = false;
                    break;
                case "Urgent / Due":
                case "Urgent":
                    _selectedCategory = "All";
                    _navigationFilter = "Urgent / Due";
                    IsSettingsSelected = false;
                    break;
                case "Archived":
                case "Archived Counters":
                    _selectedCategory = "All";
                    _navigationFilter = "Archived";
                    IsSettingsSelected = false;
                    break;
                default:
                    _navigationFilter = "All";
                    _selectedCategory = val.StartsWith("Category: ", StringComparison.OrdinalIgnoreCase)
                        ? val["Category: ".Length..].Trim()
                        : val;
                    IsSettingsSelected = false;
                    break;
            }
            OnPropertyChanged(nameof(SelectedFilterOption));
            OnPropertyChanged(nameof(NavigationFilter));
            OnPropertyChanged(nameof(SelectedCategory));
            ApplyFilterInMemory();
        }
    }

    public IReadOnlyList<StickerColorTheme> AvailableColorThemes { get; } =
        Enum.GetValues<StickerColorTheme>();

    public IReadOnlyList<ResetPeriod> AvailableResetPeriods { get; } =
        Enum.GetValues<ResetPeriod>();

    public IReadOnlyList<TargetBehavior> AvailableTargetBehaviors { get; } =
        Enum.GetValues<TargetBehavior>();

    public IReadOnlyList<ReminderMode> AvailableReminderModes { get; } =
        Enum.GetValues<ReminderMode>();

    private CounterCardViewModel? _selectedCounter;
    public CounterCardViewModel? SelectedCounter
    {
        get => _selectedCounter;
        set
        {
            if (SetProperty(ref _selectedCounter, value))
            {
                OnPropertyChanged(nameof(IsDetailPaneOpen));
            }
        }
    }

    public bool IsDetailPaneOpen => SelectedCounter != null;

    private string _searchQuery = string.Empty;
    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (SetProperty(ref _searchQuery, value))
            {
                ApplyFilterInMemory();
            }
        }
    }

    private string _selectedCategory = "All";
    public string SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (SetProperty(ref _selectedCategory, value ?? "All"))
            {
                ApplyFilterInMemory();
            }
        }
    }

    private StickerColorTheme? _selectedColorFilter;
    public StickerColorTheme? SelectedColorFilter
    {
        get => _selectedColorFilter;
        set
        {
            if (SetProperty(ref _selectedColorFilter, value))
            {
                ApplyFilterInMemory();
            }
        }
    }

    private string _navigationFilter = "All";
    public string NavigationFilter
    {
        get => _navigationFilter;
        set
        {
            if (SetProperty(ref _navigationFilter, value ?? "All"))
            {
                IsSettingsSelected = string.Equals(_navigationFilter, "Settings", StringComparison.OrdinalIgnoreCase);
                ApplyFilterInMemory();
            }
        }
    }

    private bool _isSettingsSelected;
    public bool IsSettingsSelected
    {
        get => _isSettingsSelected;
        set => SetProperty(ref _isSettingsSelected, value);
    }

    private string _newCounterTitle = string.Empty;
    public string NewCounterTitle
    {
        get => _newCounterTitle;
        set => SetProperty(ref _newCounterTitle, value);
    }

    private string _newCounterMemo = string.Empty;
    public string NewCounterMemo
    {
        get => _newCounterMemo;
        set => SetProperty(ref _newCounterMemo, value);
    }

    private string _newCounterCategory = string.Empty;
    public string NewCounterCategory
    {
        get => _newCounterCategory;
        set => SetProperty(ref _newCounterCategory, value);
    }

    private int _newCounterDefaultStep = 1;
    public int NewCounterDefaultStep
    {
        get => _newCounterDefaultStep;
        set => SetProperty(ref _newCounterDefaultStep, value == 0 ? 1 : value);
    }

    private int? _newCounterTargetValue;
    public int? NewCounterTargetValue
    {
        get => _newCounterTargetValue;
        set => SetProperty(ref _newCounterTargetValue, value);
    }

    private StickerColorTheme _newCounterColorTheme = StickerColorTheme.Yellow;
    public StickerColorTheme NewCounterColorTheme
    {
        get => _newCounterColorTheme;
        set => SetProperty(ref _newCounterColorTheme, value);
    }

    public IAsyncRelayCommand CreateCounterCommand { get; }
    public IAsyncRelayCommand<CounterCardViewModel?> DeleteCounterCommand { get; }
    public IAsyncRelayCommand RefreshCommand { get; }
    public IRelayCommand DetachAllPinnedCommand { get; }
    public IRelayCommand ClearFiltersCommand { get; }
    public IRelayCommand ToggleSidebarCommand { get; }

    public async Task RefreshAsync()
    {
        var items = await _counterService.GetCountersAsync(includeArchived: true);
        var selectedId = SelectedCounter?.Id;

        _allCounters.Clear();
        foreach (var item in items)
        {
            var logs = await _counterService.GetHistoryAsync(item.Id, 50);
            var cardVm = new CounterCardViewModel(item, _counterService, _reminderEngine, logs);
            _allCounters.Add(cardVm);
        }

        RebuildCategories();
        ApplyFilterInMemory();

        if (selectedId.HasValue)
        {
            SelectedCounter = Counters.FirstOrDefault(c => c.Id == selectedId.Value);
        }
    }

    public async Task<CounterCardViewModel> CreateCounterAsync()
    {
        var item = new CounterItem
        {
            Title = string.IsNullOrWhiteSpace(NewCounterTitle) ? App.T("New Counter") : NewCounterTitle.Trim(),
            NotepadContent = NewCounterMemo?.Trim() ?? string.Empty,
            CategoryTag = NewCounterCategory?.Trim() ?? string.Empty,
            DefaultStep = NewCounterDefaultStep == 0 ? 1 : NewCounterDefaultStep,
            TargetValue = NewCounterTargetValue,
            TargetBehavior = NewCounterTargetValue.HasValue ? TargetBehavior.GoalCelebrate : TargetBehavior.None,
            ColorTheme = NewCounterColorTheme,
            IsPinnedToDashboard = true
        };

        await _counterService.CreateCounterAsync(item);
        var cardVm = new CounterCardViewModel(item, _counterService, _reminderEngine);
        _allCounters.Insert(0, cardVm);

        NewCounterTitle = string.Empty;
        NewCounterMemo = string.Empty;
        NewCounterCategory = string.Empty;
        NewCounterDefaultStep = 1;
        NewCounterTargetValue = null;

        RebuildCategories();
        ApplyFilterInMemory();
        return cardVm;
    }

    public async Task DeleteCounterAsync(CounterCardViewModel? target)
    {
        var toDelete = target ?? SelectedCounter;
        if (toDelete == null)
        {
            return;
        }

        if (!await ConfirmDeleteAsync(toDelete.Title))
        {
            return;
        }

        await _counterService.DeleteCounterAsync(toDelete.Id);
        _allCounters.RemoveAll(c => c.Id == toDelete.Id);
        Counters.Remove(toDelete);
        if (SelectedCounter?.Id == toDelete.Id)
        {
            SelectedCounter = null;
        }

        RebuildCategories();
        WeakReferenceMessenger.Default.Send(new CounterDeletedMessage(toDelete.Id));
    }

    public void DetachAllPinned()
    {
        foreach (var counter in _allCounters.Where(c => (c.IsPinnedToDashboard || c.IsStickyWindowOpen) && !c.IsArchived))
        {
            counter.IsStickyWindowOpen = true;
            WeakReferenceMessenger.Default.Send(new OpenStickyNoteMessage(counter));
        }
    }

    public void ClearFilters()
    {
        SearchQuery = string.Empty;
        SelectedCategory = "All";
        SelectedColorFilter = null;
        NavigationFilter = "All";
        _selectedFilterOption = "All Counters";
        OnPropertyChanged(nameof(SelectedFilterOption));
    }

    private void RebuildCategories()
    {
        var distinct = _allCounters
            .Select(c => c.CategoryTag)
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(t => t, StringComparer.OrdinalIgnoreCase)
            .ToList();

        Categories.Clear();
        Categories.Add("All");
        foreach (var cat in distinct)
        {
            Categories.Add(cat);
        }

        FilterOptions.Clear();
        foreach (var filter in BuiltInFilters)
        {
            FilterOptions.Add(filter);
        }
        foreach (var cat in distinct)
        {
            FilterOptions.Add(cat);
        }
    }

    public void ApplyFilterInMemory()
    {
        IEnumerable<CounterCardViewModel> query = _allCounters;

        switch (NavigationFilter?.Trim().ToLowerInvariant())
        {
            case "pinned":
            case "pinned counters":
                query = query.Where(c => !c.IsArchived && c.IsPinnedToDashboard);
                break;
            case "urgent":
            case "urgent / due":
                query = query.Where(c => !c.IsArchived && (c.IsUrgentBadgeActive ||
                    (c.NextReminderAt.HasValue && c.NextReminderAt.Value <= DateTimeOffset.Now)));
                break;
            case "archived":
            case "archived counters":
                query = query.Where(c => c.IsArchived);
                break;
            case "all":
            case "all counters":
            default:
                query = query.Where(c => !c.IsArchived);
                break;
        }

        if (!string.IsNullOrWhiteSpace(SelectedCategory) &&
            !string.Equals(SelectedCategory, "All", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(SelectedCategory, "All Counters", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(c => string.Equals(c.CategoryTag, SelectedCategory, StringComparison.OrdinalIgnoreCase));
        }

        if (SelectedColorFilter.HasValue)
        {
            query = query.Where(c => c.ColorTheme == SelectedColorFilter.Value);
        }

        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            var term = SearchQuery.Trim();
            query = query.Where(c =>
                c.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                c.CategoryTag.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                c.NotepadContent.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                c.RecentLogs.Any(l => l.StepMemo.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        var filtered = query
            .OrderByDescending(c => c.IsUrgentBadgeActive)
            .ThenByDescending(c => c.IsPinnedToDashboard)
            .ThenByDescending(c => c.UpdatedAt)
            .ToList();

        Counters.Clear();
        foreach (var item in filtered)
        {
            Counters.Add(item);
        }
    }

    public void Receive(CounterUpdatedMessage message)
    {
        var existing = _allCounters.FirstOrDefault(c => c.Id == message.Value.Id);
        if (existing != null)
        {
            existing.SyncFromModel(message.Value);
            RebuildCategories();
            ApplyFilterInMemory();
        }
    }

    public void Receive(CounterDeletedMessage message)
    {
        _allCounters.RemoveAll(c => c.Id == message.Value);
        var inView = Counters.FirstOrDefault(c => c.Id == message.Value);
        if (inView != null)
        {
            Counters.Remove(inView);
        }
    }
}
