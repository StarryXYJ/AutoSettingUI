using System.Collections;
using AutoSettingUI.Core.Interfaces;
using AutoSettingUI.Core.Models;
using AutoSettingUI.Core.Providers;

namespace AutoSettingUI.Extension.Shared;

// A panel-scoped fallback for targets that are not covered by the registered provider.
internal sealed class FallbackSettingProvider : ISettingDescriptorProvider, IPropertyValueAccessor
{
    private readonly ISettingDescriptorProvider _primary;
    private readonly IPropertyValueAccessor? _primaryAccessor;
    private readonly ReflectionSettingDescriptorProvider _fallback = new();
    private readonly ReflectionPropertyAccessor _fallbackAccessor = new();

    public FallbackSettingProvider(ISettingDescriptorProvider primary, IPropertyValueAccessor? primaryAccessor, IEnumerable targets)
    {
        _primary = primary;
        _primaryAccessor = primaryAccessor;
        foreach (var target in targets)
            if (target is not null && !_primary.HasDescriptor(target.GetType()))
                _fallback.RegisterType(target.GetType());
    }

    public SettingClassDescriptor? GetDescriptor(Type type) => _primary.GetDescriptor(type) ?? _fallback.GetDescriptor(type);
    public SettingClassDescriptor? GetDescriptor(string typeName) => _primary.GetDescriptor(typeName) ?? _fallback.GetDescriptor(typeName);
    public IReadOnlyList<SettingClassDescriptor> GetAllDescriptors() => _primary.GetAllDescriptors().Concat(_fallback.GetAllDescriptors()).ToArray();
    public bool HasDescriptor(Type type) => _primary.HasDescriptor(type) || _fallback.HasDescriptor(type);
    public bool HasDescriptor(string typeName) => _primary.HasDescriptor(typeName) || _fallback.HasDescriptor(typeName);

    private IPropertyValueAccessor? AccessorFor(object target) => _primary.HasDescriptor(target.GetType()) ? _primaryAccessor : _fallbackAccessor;
    public object? GetValue(object target, string propertyName) => AccessorFor(target)?.GetValue(target, propertyName);
    public void SetValue(object target, string propertyName, object? value) => AccessorFor(target)?.SetValue(target, propertyName, value);
    public object? GetEnumValue(string typeName, string value) => _primaryAccessor?.GetEnumValue(typeName, value) ?? _fallbackAccessor.GetEnumValue(typeName, value);
    public object? GetEnumValue(Type enumType, string value) => _primaryAccessor?.GetEnumValue(enumType, value) ?? _fallbackAccessor.GetEnumValue(enumType, value);
}
