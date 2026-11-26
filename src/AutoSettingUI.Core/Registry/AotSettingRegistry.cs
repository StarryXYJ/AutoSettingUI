using AutoSettingUI.Core.Interfaces;
using AutoSettingUI.Core.Models;
using System.Runtime.Loader;

namespace AutoSettingUI.Core.Registry;

public static class AotSettingRegistry
{
    private static readonly List<ISettingDescriptorProvider> _providers = [];
    private static readonly List<IPropertyValueAccessor> _accessors = [];
    private static readonly Dictionary<ISettingDescriptorProvider, HashSet<IPropertyValueAccessor>> _providerAccessors = [];
    private static readonly HashSet<IPropertyValueAccessor> _standaloneAccessors = [];
    private static readonly Dictionary<ISettingDescriptorProvider, (AssemblyLoadContext Context, Action<AssemblyLoadContext> Handler)> _unloadHandlers = [];

    private static ISettingDescriptorProvider? _legacyProvider;
    private static IPropertyValueAccessor? _legacyAccessor;

    public static ISettingDescriptorProvider? Provider
    {
        get => _legacyProvider ?? CreateCompositeProvider();
        set
        {
            _legacyProvider = value;
            if (value != null && !_providers.Contains(value))
            {
                _providers.Insert(0, value);
            }
        }
    }

    public static IPropertyValueAccessor? Accessor
    {
        get => _legacyAccessor ?? CreateCompositeAccessor();
        set
        {
            _legacyAccessor = value;
            if (value != null)
                _standaloneAccessors.Add(value);
            if (value != null && !_accessors.Contains(value))
            {
                _accessors.Insert(0, value);
            }
        }
    }

    public static void RegisterProvider(ISettingDescriptorProvider provider, IPropertyValueAccessor? accessor = null)
    {
        if (provider == null) return;

        if (!_providers.Contains(provider))
        {
            _providers.Add(provider);
        }

        var context = AssemblyLoadContext.GetLoadContext(provider.GetType().Assembly);
        if (context is { IsCollectible: true } && !_unloadHandlers.ContainsKey(provider))
        {
            Action<AssemblyLoadContext> handler = _ => UnregisterProvider(provider);
            _unloadHandlers.Add(provider, (context, handler));
            context.Unloading += handler;
        }

        var associatedAccessor = accessor ?? provider as IPropertyValueAccessor;
        if (associatedAccessor != null)
        {
            if (!_providerAccessors.TryGetValue(provider, out var associated))
                _providerAccessors[provider] = associated = [];
            associated.Add(associatedAccessor);
            if (!_accessors.Contains(associatedAccessor))
                _accessors.Add(associatedAccessor);
        }

        _legacyProvider = null;
        _legacyAccessor = null;
    }

    public static void UnregisterProvider(ISettingDescriptorProvider provider)
    {
        if (_unloadHandlers.Remove(provider, out var registration))
            registration.Context.Unloading -= registration.Handler;
        _providers.Remove(provider);
        if (_providerAccessors.Remove(provider, out var associated))
        {
            foreach (var accessor in associated)
            {
                if (!_standaloneAccessors.Contains(accessor) &&
                    !_providerAccessors.Values.Any(other => other.Contains(accessor)))
                    _accessors.Remove(accessor);
            }
        }
        if (Equals(_legacyProvider, provider))
            _legacyProvider = null;
    }

    public static IReadOnlyList<ISettingDescriptorProvider> GetAllProviders() => _providers.AsReadOnly();

    public static void Clear()
    {
        foreach (var registration in _unloadHandlers.Values)
            registration.Context.Unloading -= registration.Handler;
        _unloadHandlers.Clear();
        _providers.Clear();
        _accessors.Clear();
        _providerAccessors.Clear();
        _standaloneAccessors.Clear();
        _legacyProvider = null;
        _legacyAccessor = null;
    }

    private static ISettingDescriptorProvider? CreateCompositeProvider()
    {
        if (_providers.Count == 0) return null;
        if (_providers.Count == 1) return _providers[0];
        return new CompositeSettingDescriptorProvider(_providers);
    }

    private static IPropertyValueAccessor? CreateCompositeAccessor()
    {
        if (_accessors.Count == 0) return null;
        if (_accessors.Count == 1) return _accessors[0];
        return new CompositePropertyValueAccessor(_accessors);
    }

    private sealed class CompositeSettingDescriptorProvider : ISettingDescriptorProvider
    {
        private readonly IReadOnlyList<ISettingDescriptorProvider> _providers;

        public CompositeSettingDescriptorProvider(IReadOnlyList<ISettingDescriptorProvider> providers)
        {
            _providers = providers;
        }

        public SettingClassDescriptor? GetDescriptor(Type type)
        {
            foreach (var provider in _providers)
            {
                var descriptor = provider.GetDescriptor(type);
                if (descriptor != null) return descriptor;
            }
            return null;
        }

        public SettingClassDescriptor? GetDescriptor(string typeName)
        {
            foreach (var provider in _providers)
            {
                var descriptor = provider.GetDescriptor(typeName);
                if (descriptor != null) return descriptor;
            }
            return null;
        }

        public IReadOnlyList<SettingClassDescriptor> GetAllDescriptors()
        {
            var result = new List<SettingClassDescriptor>();
            foreach (var provider in _providers)
            {
                result.AddRange(provider.GetAllDescriptors());
            }
            return result;
        }

        public bool HasDescriptor(Type type)
        {
            foreach (var provider in _providers)
            {
                if (provider.HasDescriptor(type)) return true;
            }
            return false;
        }

        public bool HasDescriptor(string typeName)
        {
            foreach (var provider in _providers)
            {
                if (provider.HasDescriptor(typeName)) return true;
            }
            return false;
        }
    }

    private sealed class CompositePropertyValueAccessor : IPropertyValueAccessor
    {
        private readonly IReadOnlyList<IPropertyValueAccessor> _accessors;

        public CompositePropertyValueAccessor(IReadOnlyList<IPropertyValueAccessor> accessors)
        {
            _accessors = accessors;
        }

        public object? GetValue(object target, string propertyName)
        {
            if (TryFindAccessor(target.GetType(), out var selected))
                return selected!.GetValue(target, propertyName);
            foreach (var accessor in _accessors)
            {
                var value = accessor.GetValue(target, propertyName);
                if (value != null) return value;
            }
            return null;
        }

        public void SetValue(object target, string propertyName, object? value)
        {
            if (TryFindAccessor(target.GetType(), out var selected))
            {
                selected!.SetValue(target, propertyName, value);
                return;
            }
            foreach (var accessor in _accessors)
            {
                accessor.SetValue(target, propertyName, value);
            }
        }

        private bool TryFindAccessor(Type targetType, out IPropertyValueAccessor? accessor)
        {
            foreach (var provider in _providers)
            {
                if (!provider.HasDescriptor(targetType) || !_providerAccessors.TryGetValue(provider, out var associated))
                    continue;
                foreach (var candidate in _accessors)
                {
                    if (!associated.Contains(candidate)) continue;
                    accessor = candidate;
                    return true;
                }
            }
            accessor = null;
            return false;
        }

        public object? GetEnumValue(string typeName, string value)
        {
            foreach (var accessor in _accessors)
            {
                var result = accessor.GetEnumValue(typeName, value);
                if (result != null) return result;
            }
            return null;
        }

        public object? GetEnumValue(Type enumType, string value)
        {
            foreach (var accessor in _accessors)
            {
                var result = accessor.GetEnumValue(enumType, value);
                if (result != null) return result;
            }
            return null;
        }
    }
}
