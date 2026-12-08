using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Input;

namespace CommunityToolkit.Mvvm.ComponentModel
{
    public abstract class ObservableObject : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        protected bool SetProperty<T>(ref T field, T newValue, [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, newValue))
            {
                return false;
            }

            field = newValue;
            OnPropertyChanged(propertyName);
            return true;
        }
    }
}

namespace CommunityToolkit.Mvvm.Input
{
    public interface IRelayCommand : ICommand
    {
        void NotifyCanExecuteChanged();
    }

    public interface IRelayCommand<in T> : IRelayCommand
    {
        bool CanExecute(T? parameter);
        void Execute(T? parameter);
    }

    public interface IAsyncRelayCommand : IRelayCommand
    {
        Task ExecuteAsync(object? parameter);
    }

    public interface IAsyncRelayCommand<in T> : IAsyncRelayCommand, IRelayCommand<T>
    {
        Task ExecuteAsync(T? parameter);
    }

    public sealed class RelayCommand : IRelayCommand
    {
        private readonly Action _execute;
        private readonly Func<bool>? _canExecute;

        public RelayCommand(Action execute, Func<bool>? canExecute = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
        }

        public event EventHandler? CanExecuteChanged;

        public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);

        public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;

        public void Execute(object? parameter) => _execute();
    }

    public sealed class RelayCommand<T> : IRelayCommand<T>
    {
        private readonly Action<T?> _execute;
        private readonly Predicate<T?>? _canExecute;

        public RelayCommand(Action<T?> execute, Predicate<T?>? canExecute = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
        }

        public event EventHandler? CanExecuteChanged;

        public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);

        public bool CanExecute(T? parameter) => _canExecute?.Invoke(parameter) ?? true;

        public bool CanExecute(object? parameter)
        {
            if (parameter is T t) return CanExecute(t);
            return CanExecute(default);
        }

        public void Execute(T? parameter) => _execute(parameter);

        public void Execute(object? parameter)
        {
            if (parameter is T t)
            {
                Execute(t);
            }
            else if (parameter is string s && typeof(T).IsEnum && Enum.TryParse(typeof(T), s, true, out var enumVal))
            {
                Execute((T)enumVal!);
            }
            else
            {
                Execute(default);
            }
        }
    }

    public sealed class AsyncRelayCommand : IAsyncRelayCommand
    {
        private readonly Func<Task> _execute;
        private readonly Func<bool>? _canExecute;

        public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
        }

        public event EventHandler? CanExecuteChanged;

        public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);

        public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;

        public void Execute(object? parameter) => _ = ExecuteAsync(parameter);

        public Task ExecuteAsync(object? parameter) => _execute();
    }

    public sealed class AsyncRelayCommand<T> : IAsyncRelayCommand<T>
    {
        private readonly Func<T?, Task> _execute;
        private readonly Predicate<T?>? _canExecute;

        public AsyncRelayCommand(Func<T?, Task> execute, Predicate<T?>? canExecute = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
        }

        public event EventHandler? CanExecuteChanged;

        public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);

        public bool CanExecute(T? parameter) => _canExecute?.Invoke(parameter) ?? true;

        public bool CanExecute(object? parameter)
        {
            if (parameter is T t) return CanExecute(t);
            return CanExecute(default);
        }

        public void Execute(T? parameter) => _ = ExecuteAsync(parameter);

        public void Execute(object? parameter) => _ = ExecuteAsync(parameter);

        public Task ExecuteAsync(T? parameter) => _execute(parameter);

        public Task ExecuteAsync(object? parameter)
        {
            if (parameter is T t) return _execute(t);
            return _execute(default);
        }
    }
}

namespace CommunityToolkit.Mvvm.Messaging.Messages
{
    public class ValueChangedMessage<T>
    {
        public ValueChangedMessage(T value)
        {
            Value = value;
        }

        public T Value { get; }
    }
}

namespace CommunityToolkit.Mvvm.Messaging
{
    public interface IRecipient<in TMessage> where TMessage : class
    {
        void Receive(TMessage message);
    }

    public sealed class WeakReferenceMessenger
    {
        public static WeakReferenceMessenger Default { get; } = new();

        private readonly object _lock = new();
        private readonly List<WeakReference> _recipients = new();

        public void RegisterAll(object recipient)
        {
            if (recipient is null) return;
            lock (_lock)
            {
                _recipients.RemoveAll(r => !r.IsAlive || ReferenceEquals(r.Target, recipient));
                _recipients.Add(new WeakReference(recipient));
            }
        }

        public TMessage Send<TMessage>(TMessage message) where TMessage : class
        {
            List<object> targets = new();
            lock (_lock)
            {
                for (int i = _recipients.Count - 1; i >= 0; i--)
                {
                    var target = _recipients[i].Target;
                    if (target is null)
                    {
                        _recipients.RemoveAt(i);
                    }
                    else
                    {
                        targets.Add(target);
                    }
                }
            }

            foreach (var target in targets)
            {
                if (target is IRecipient<TMessage> typedRecipient)
                {
                    typedRecipient.Receive(message);
                }
            }

            return message;
        }
    }
}
