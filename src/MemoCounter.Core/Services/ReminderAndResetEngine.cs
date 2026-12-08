using System.Globalization;
using MemoCounter.Core.Models;

namespace MemoCounter.Core.Services;

public class ReminderAndResetEngine
{
    private readonly CounterService _counterService;

    public event EventHandler<CounterItem>? ReminderTriggered;
    public event EventHandler<StepResult>? AutoResetCompleted;

    public ReminderAndResetEngine(CounterService counterService)
    {
        _counterService = counterService ?? throw new ArgumentNullException(nameof(counterService));
    }

    public async Task<IReadOnlyList<CounterItem>> EvaluateTickAsync(DateTimeOffset now)
    {
        var counters = await _counterService.GetCountersAsync(includeArchived: false);
        var triggeredCounters = new List<CounterItem>();

        foreach (var counter in counters)
        {
            var workingCounter = counter;
            bool wasModified = false;

            if (IsResetDue(workingCounter, now))
            {
                var referenceTime = (workingCounter.LastResetAt ?? workingCounter.CreatedAt).ToOffset(now.Offset);
                var periodLabel = FormatPeriodLabel(workingCounter.AutoResetPeriod, referenceTime);
                var stepResult = await _counterService.ResetCounterAsync(
                    workingCounter.Id,
                    reasonMemo: $"Scheduled {workingCounter.AutoResetPeriod} auto-reset ({periodLabel}). Final count: {workingCounter.CurrentValue}",
                    isScheduledAutoReset: true,
                    periodLabel: periodLabel);

                workingCounter = stepResult.Counter;
                wasModified = true;

                AutoResetCompleted?.Invoke(this, stepResult);
            }

            bool reminderFired = false;
            if (workingCounter.ReminderMode != ReminderMode.None &&
                workingCounter.NextReminderAt.HasValue &&
                workingCounter.NextReminderAt.Value <= now)
            {
                workingCounter.IsUrgentBadgeActive = true;
                reminderFired = true;
                wasModified = true;

                if (workingCounter.RecurringReminderInterval.HasValue &&
                    workingCounter.RecurringReminderInterval.Value > TimeSpan.Zero)
                {
                    var interval = workingCounter.RecurringReminderInterval.Value;
                    var next = workingCounter.NextReminderAt.Value;
                    while (next <= now)
                    {
                        next = next.Add(interval);
                    }
                    workingCounter.NextReminderAt = next;
                }
                else
                {
                    workingCounter.NextReminderAt = null;
                }
            }

            if (wasModified)
            {
                if (reminderFired)
                {
                    await _counterService.UpdateReminderStateAsync(workingCounter, now);
                }
                triggeredCounters.Add(workingCounter);
            }

            if (reminderFired)
            {
                ReminderTriggered?.Invoke(this, workingCounter);
            }
        }

        return triggeredCounters;
    }

    public static bool IsResetDue(CounterItem counter, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(counter);

        if (counter.AutoResetPeriod == ResetPeriod.None)
        {
            return false;
        }

        var baseline = (counter.LastResetAt ?? counter.CreatedAt).ToOffset(now.Offset);
        if (now <= baseline)
        {
            return false;
        }

        return counter.AutoResetPeriod switch
        {
            ResetPeriod.Daily => now.Date > baseline.Date,
            ResetPeriod.Weekly => GetStartOfWeek(now.Date) > GetStartOfWeek(baseline.Date),
            ResetPeriod.Monthly => (now.Year > baseline.Year) || (now.Year == baseline.Year && now.Month > baseline.Month),
            _ => false
        };
    }

    public static string FormatPeriodLabel(ResetPeriod period, DateTimeOffset referenceTime)
    {
        return period switch
        {
            ResetPeriod.Daily => referenceTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            ResetPeriod.Weekly => $"{ISOWeek.GetYear(referenceTime.DateTime)}-W{ISOWeek.GetWeekOfYear(referenceTime.DateTime):D2}",
            ResetPeriod.Monthly => referenceTime.ToString("yyyy-MM", CultureInfo.InvariantCulture),
            _ => referenceTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
        };
    }

    public async Task<CounterItem?> SnoozeReminderAsync(Guid counterId, TimeSpan snoozeDuration, DateTimeOffset? now = null)
    {
        var counter = await _counterService.GetCounterAsync(counterId).ConfigureAwait(false);
        if (counter is null)
        {
            return null;
        }

        var baseTime = now ?? DateTimeOffset.UtcNow;
        counter.IsUrgentBadgeActive = false;
        counter.NextReminderAt = baseTime.Add(snoozeDuration);
        if (counter.ReminderMode == ReminderMode.None)
        {
            counter.ReminderMode = ReminderMode.Both;
        }

        await _counterService.UpdateReminderStateAsync(counter, baseTime).ConfigureAwait(false);
        return counter;
    }

    public async Task<CounterItem?> DismissReminderAsync(Guid counterId)
    {
        var counter = await _counterService.GetCounterAsync(counterId).ConfigureAwait(false);
        if (counter is null)
        {
            return null;
        }

        counter.IsUrgentBadgeActive = false;
        await _counterService.UpdateReminderStateAsync(counter, DateTimeOffset.UtcNow).ConfigureAwait(false);
        return counter;
    }

    private static DateTime GetStartOfWeek(DateTime date)
    {
        int diff = (7 + (date.DayOfWeek - DayOfWeek.Monday)) % 7;
        return date.AddDays(-diff).Date;
    }
}
