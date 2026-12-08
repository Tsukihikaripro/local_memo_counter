using CommunityToolkit.Mvvm.Messaging.Messages;
using MemoCounter.Core.Models;

namespace MemoCounter.App.ViewModels;

/// <summary>
/// Broadcast when a counter's value, metadata, notepad, or reminder state changes.
/// </summary>
public sealed class CounterUpdatedMessage : ValueChangedMessage<CounterItem>
{
    public CounterUpdatedMessage(CounterItem counter, StepResult? stepResult = null)
        : base(counter)
    {
        StepResult = stepResult;
    }

    public StepResult? StepResult { get; }
}

/// <summary>
/// Broadcast when a counter is deleted.
/// </summary>
public sealed class CounterDeletedMessage : ValueChangedMessage<Guid>
{
    public CounterDeletedMessage(Guid counterId)
        : base(counterId)
    {
    }
}

/// <summary>
/// Broadcast when the user requests opening or focusing a floating sticky note window for a counter.
/// </summary>
public sealed class OpenStickyNoteMessage : ValueChangedMessage<CounterCardViewModel>
{
    public OpenStickyNoteMessage(CounterCardViewModel cardViewModel)
        : base(cardViewModel)
    {
    }
}

/// <summary>
/// Broadcast when a floating sticky note window requests closing/docking.
/// </summary>
public sealed class CloseStickyNoteMessage : ValueChangedMessage<Guid>
{
    public CloseStickyNoteMessage(Guid counterId)
        : base(counterId)
    {
    }
}

/// <summary>
/// Broadcast when global application settings are updated.
/// </summary>
public sealed class AppSettingsChangedMessage : ValueChangedMessage<AppSettings>
{
    public AppSettingsChangedMessage(AppSettings settings)
        : base(settings)
    {
    }
}
