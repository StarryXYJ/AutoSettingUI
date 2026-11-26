using System.ComponentModel;
using Avalonia.Data;
using Avalonia.Data.Core;
using Avalonia.Data.Core.Plugins;
using Avalonia.Threading;

namespace AutoSettingUI.Internal;

// A compiled path avoids Avalonia's global reflection plugin caches, which retain collectible types.
internal sealed class TargetPropertyAccessor(WeakReference<object?> target, IPropertyInfo property) : IPropertyAccessor
{
    private Action<object?>? _listener;
    public Type PropertyType => property.PropertyType;
    public object? Value => target.TryGetTarget(out var value) && value is not null ? property.Get(value) : null;

    public bool SetValue(object? value, BindingPriority priority)
    {
        if (!property.CanSet || !target.TryGetTarget(out var instance) || instance is null) return false;
        property.Set(instance, value);
        return true;
    }

    public void Subscribe(Action<object?> listener)
    {
        _listener = listener;
        if (target.TryGetTarget(out var instance) && instance is INotifyPropertyChanged notify)
            notify.PropertyChanged += OnPropertyChanged;
        listener(Value);
    }

    public void Unsubscribe()
    {
        if (target.TryGetTarget(out var instance) && instance is INotifyPropertyChanged notify)
            notify.PropertyChanged -= OnPropertyChanged;
        _listener = null;
    }

    public void Dispose() => Unsubscribe();

    private void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == property.Name)
        {
            if (Dispatcher.UIThread.CheckAccess()) _listener?.Invoke(Value);
            else Dispatcher.UIThread.Post(() => _listener?.Invoke(Value));
        }
    }
}
