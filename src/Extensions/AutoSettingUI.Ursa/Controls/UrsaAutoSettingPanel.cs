using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Markup.Xaml.MarkupExtensions.CompiledBindings;
using Avalonia.VisualTree;
using Avalonia.Threading;
using AutoSettingUI.Core.Attributes;
using AutoSettingUI.Core.Interfaces;
using AutoSettingUI.Core.Models;
using AutoSettingUI.Core.Providers;
using AutoSettingUI.Internal;
using AutoSettingUI.Extension.Shared;

namespace AutoSettingUI.Ursa.Controls;

/// <summary>
/// Ursa implementation of the AutoSettingPanel control with CardBorder theming.
/// </summary>
public class UrsaAutoSettingPanel : TemplatedControl
{
    private ScrollViewer? _formScrollViewer;
    private global::Avalonia.Controls.TreeView? _navigationTree;
    private ISettingDescriptorProvider? _effectiveProvider;
    private IPropertyValueAccessor? _accessor;
    private bool _ownsReflectionProvider;
    private bool _ownsGeneratedProvider;
    private bool _usesRegistryProvider;
    private readonly ObservableCollection<NavigationNode> _navigationNodes = new();
    private readonly Dictionary<string, global::Avalonia.Controls.Control> _sectionControlMap = new();
    private IEnumerable? _previousTargets;
    private readonly List<UrsaDelegateCommand> _commands = new();
    private readonly List<INotifyPropertyChanged> _subscribedTargets = new();
    private readonly List<Action> _controlCleanup = new();
    private readonly List<IDisposable> _targetBindings = new();
    private readonly List<(global::Avalonia.Controls.Control Control, Func<bool> IsReadOnlyGetter)> _readOnlyControls = new();
    private readonly List<(global::Avalonia.Controls.Control Control, Func<bool> IsVisibleGetter)> _visibilityControls = new();
    private readonly List<(TextBlock TextBlock, string? ResourceKey, string FallbackText)> _localizedTextBlocks = new();
    private readonly List<(global::Avalonia.Controls.Control Control, string? PlaceholderKey, string? PlaceholderFallback)> _localizedPlaceholders = new();
    private readonly List<(global::Avalonia.Controls.Control Control, string PropertyName, object Target, Action<global::Avalonia.Controls.Control, object?> UpdateAction)> _valueControls = new();

    #region Styled Properties

    /// <summary>
    /// Defines the <see cref="Title"/> property.
    /// </summary>
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<UrsaAutoSettingPanel, string?>(nameof(Title));

    /// <summary>
    /// Defines the <see cref="Targets"/> property.
    /// </summary>
    public static readonly StyledProperty<IEnumerable?> TargetsProperty =
        AvaloniaProperty.Register<UrsaAutoSettingPanel, IEnumerable?>(nameof(Targets));

    /// <summary>
    /// Defines the <see cref="DescriptorProvider"/> property.
    /// </summary>
    public static readonly StyledProperty<ISettingDescriptorProvider?> DescriptorProviderProperty =
        AvaloniaProperty.Register<UrsaAutoSettingPanel, ISettingDescriptorProvider?>(nameof(DescriptorProvider));

    /// <summary>
    /// Defines the <see cref="ShowNavigation"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> ShowNavigationProperty =
        AvaloniaProperty.Register<UrsaAutoSettingPanel, bool>(nameof(ShowNavigation), true);

    /// <summary>
    /// Defines the <see cref="NavigationWidth"/> property.
    /// </summary>
    public static readonly StyledProperty<double> NavigationWidthProperty =
        AvaloniaProperty.Register<UrsaAutoSettingPanel, double>(nameof(NavigationWidth), 220);

    /// <summary>
    /// Defines the <see cref="UseCardBorderTheme"/> property.
    /// </summary>
    public static readonly StyledProperty<bool> UseCardBorderThemeProperty =
        AvaloniaProperty.Register<UrsaAutoSettingPanel, bool>(nameof(UseCardBorderTheme), true);

    /// <summary>
    /// Defines the <see cref="PropertyAccessor"/> property.
    /// </summary>
    public static readonly StyledProperty<IPropertyValueAccessor?> PropertyAccessorProperty =
        AvaloniaProperty.Register<UrsaAutoSettingPanel, IPropertyValueAccessor?>(nameof(PropertyAccessor));

    /// <summary>
    /// Defines the <see cref="LocalizationService"/> property.
    /// </summary>
    public static readonly StyledProperty<ILocalizationService?> LocalizationServiceProperty =
        AvaloniaProperty.Register<UrsaAutoSettingPanel, ILocalizationService?>(nameof(LocalizationService));

    #endregion

    #region Properties

    /// <summary>
    /// Gets or sets the title of the panel.
    /// </summary>
    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>
    /// Gets or sets the collection of target objects to display.
    /// </summary>
    public IEnumerable? Targets
    {
        get => GetValue(TargetsProperty);
        set => SetValue(TargetsProperty, value);
    }

    /// <summary>
    /// Gets or sets the current target object being edited (for backward compatibility).
    /// </summary>
    [Obsolete("Use Targets property instead")]
    public object? CurrentTarget
    {
        get => Targets?.Cast<object?>().FirstOrDefault();
        set => Targets = value is not null ? new[] { value } : null;
    }

    /// <summary>
    /// Gets or sets the descriptor provider.
    /// </summary>
    public ISettingDescriptorProvider? DescriptorProvider
    {
        get => GetValue(DescriptorProviderProperty);
        set => SetValue(DescriptorProviderProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether to show the navigation panel.
    /// </summary>
    public bool ShowNavigation
    {
        get => GetValue(ShowNavigationProperty);
        set => SetValue(ShowNavigationProperty, value);
    }

    /// <summary>
    /// Gets or sets the width of the navigation panel.
    /// </summary>
    public double NavigationWidth
    {
        get => GetValue(NavigationWidthProperty);
        set => SetValue(NavigationWidthProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether to use CardBorder theme for sections.
    /// </summary>
    public bool UseCardBorderTheme
    {
        get => GetValue(UseCardBorderThemeProperty);
        set => SetValue(UseCardBorderThemeProperty, value);
    }

    /// <summary>
    /// Gets or sets the property accessor used to get and set values on target objects.
    /// Inject the source-generated <c>GeneratedSettingProvider</c> here for AOT compatibility.
    /// Falls back to <see cref="ReflectionPropertyAccessor"/> if not set.
    /// </summary>
    public IPropertyValueAccessor? PropertyAccessor
    {
        get => GetValue(PropertyAccessorProperty);
        set => SetValue(PropertyAccessorProperty, value);
    }

    /// <summary>
    /// Gets or sets the localization service for dynamic language switching.
    /// Resource-key headings and labels refresh when the service reports a change.
    /// </summary>
    public ILocalizationService? LocalizationService
    {
        get => GetValue(LocalizationServiceProperty);
        set => SetValue(LocalizationServiceProperty, value);
    }

    #endregion

    /// <summary>
    /// Initializes a new instance of the <see cref="UrsaAutoSettingPanel"/> class.
    /// </summary>
    public UrsaAutoSettingPanel()
    {
    }

    /// <summary>
    /// Refreshes all dynamic states (CanExecute for commands, dynamic ReadOnly states).
    /// Call this method when underlying data changes that affects CanExecute or ReadOnly conditions.
    /// </summary>
    public void Refresh()
    {
        // Raise CanExecuteChanged for all commands
        foreach (var command in _commands)
        {
            command.RaiseCanExecuteChanged();
        }

        // Update IsEnabled/IsReadOnly state for controls with dynamic conditions
        foreach (var (control, isReadOnlyGetter) in _readOnlyControls)
        {
            var isReadOnly = isReadOnlyGetter();
            if (control is TextBox textBox)
            {
                textBox.IsReadOnly = isReadOnly;
            }
            else if (control is global::Avalonia.Controls.Primitives.ToggleButton toggleButton)
            {
                toggleButton.IsEnabled = !isReadOnly;
            }
            else if (control is CheckBox checkBox)
            {
                checkBox.IsEnabled = !isReadOnly;
            }
            else if (control is ComboBox comboBox)
            {
                comboBox.IsEnabled = !isReadOnly;
            }
            else if (control is Slider slider)
            {
                slider.IsEnabled = !isReadOnly;
            }
            else if (control is Button button)
            {
                button.IsEnabled = !isReadOnly;
            }
            else if (control is global::Ursa.Controls.NumericUpDown numericUpDown)
            {
                numericUpDown.IsEnabled = !isReadOnly;
            }
            else
            {
                // Generic fallback
                control.IsEnabled = !isReadOnly;
            }
        }

        // Update IsVisible state for controls with dynamic visibility
        foreach (var (control, isVisibleGetter) in _visibilityControls)
        {
            control.IsVisible = isVisibleGetter();
        }
    }

    /// <summary>
    /// Handles PropertyChanged events from target objects to refresh commands.
    /// </summary>
    private void OnTargetPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!Dispatcher.UIThread.CheckAccess())
        {
            Dispatcher.UIThread.Post(() => OnTargetPropertyChanged(sender, e));
            return;
        }
        if (sender is not null && !_subscribedTargets.Any(target => ReferenceEquals(target, sender))) return;
        // Refresh all commands when any property changes
        Refresh();

        // Update control values for the changed property
        if (sender != null)
        {
            foreach (var (control, propName, target, updateAction) in _valueControls)
            {
                if (ReferenceEquals(target, sender) && (string.IsNullOrEmpty(e.PropertyName) || propName == e.PropertyName))
                {
                    var value = _accessor?.GetValue(target, propName);
                    updateAction(control, value);
                }
            }
        }
    }

    private bool _localizationAttached;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _localizationAttached = true;
        if (LocalizationService is { } service)
            service.LocalizationChanged += OnLocalizationChanged;
        UpdateLocalizedTexts();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (LocalizationService is { } service)
            service.LocalizationChanged -= OnLocalizationChanged;
        _localizationAttached = false;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnLocalizationChanged(object? sender, EventArgs e)
    {
        if (Dispatcher.UIThread.CheckAccess())
            UpdateLocalizedTexts();
        else
            Dispatcher.UIThread.Post(UpdateLocalizedTexts);
    }

    private void UpdateLocalizedTexts()
    {
        var service = LocalizationService;

        foreach (var (textBlock, resourceKey, fallbackText) in _localizedTextBlocks)
        {
            if (!string.IsNullOrEmpty(resourceKey))
            {
                textBlock.Text = ResolveLocalizedText(service, resourceKey, fallbackText);
            }
        }

        foreach (var (control, placeholderKey, placeholderFallback) in _localizedPlaceholders)
        {
            if (!string.IsNullOrEmpty(placeholderKey))
            {
                var localizedPlaceholder = ResolveLocalizedText(service, placeholderKey, placeholderFallback ?? placeholderKey);
                if (control is TextBox textBox)
                {
                    textBox.Watermark = localizedPlaceholder;
                }
            }
        }

        foreach (var navNode in _navigationNodes)
        {
            UpdateNavigationNodeTitle(navNode, service);
        }
    }

    private static string ResolveLocalizedText(ILocalizationService? service, string key, string fallback)
    {
        var text = service?.GetString(key);
        return string.IsNullOrEmpty(text) ? fallback : text;
    }

    private void UpdateNavigationNodeTitle(NavigationNode node, ILocalizationService? service)
    {
        if (!string.IsNullOrEmpty(node.TitleKey))
        {
            node.Title = ResolveLocalizedText(service, node.TitleKey, node.TitleKey);
        }

        foreach (var child in node.Children)
        {
            UpdateNavigationNodeTitle(child, service);
        }
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);

        _formScrollViewer = e.NameScope.Find<ScrollViewer>("PART_FormScrollViewer");
        _navigationTree = e.NameScope.Find<global::Avalonia.Controls.TreeView>("PART_Navigation");

        if (_navigationTree is not null)
        {
            _navigationTree.SelectionChanged += OnNavigationSelectionChanged;
        }

        InitializeProvider();
        
        // Only build UI if we have all required components
        if (_effectiveProvider is not null && Targets is not null && _formScrollViewer is not null)
        {
            BuildUI();
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == DescriptorProviderProperty && change.NewValue is ISettingDescriptorProvider provider)
        {
            _effectiveProvider = provider;
            _ownsReflectionProvider = _ownsGeneratedProvider = _usesRegistryProvider = false;
            if (provider is IPropertyValueAccessor acc)
                _accessor = acc;
            BuildUI();
        }
        else if (change.Property == DescriptorProviderProperty && change.NewValue is null)
        {
            _effectiveProvider = null;
            _ownsReflectionProvider = _ownsGeneratedProvider = _usesRegistryProvider = false;
            _accessor = PropertyAccessor;
            InitializeProvider();
            BuildUI();
        }
        else if (change.Property == PropertyAccessorProperty && change.NewValue is IPropertyValueAccessor injectedAcc)
        {
            _accessor = injectedAcc;
            BuildUI();
        }
        else if (change.Property == PropertyAccessorProperty && change.NewValue is null)
        {
            _accessor = DescriptorProvider as IPropertyValueAccessor;
            if (DescriptorProvider is null)
            {
                _effectiveProvider = null;
                _ownsReflectionProvider = _ownsGeneratedProvider = _usesRegistryProvider = false;
                InitializeProvider();
            }
            BuildUI();
        }
        else if (change.Property == LocalizationServiceProperty)
        {
            if (_localizationAttached && change.OldValue is ILocalizationService oldService)
            {
                oldService.LocalizationChanged -= OnLocalizationChanged;
            }
            
            if (_localizationAttached && change.NewValue is ILocalizationService newService)
            {
                newService.LocalizationChanged += OnLocalizationChanged;
            }
            
            UpdateLocalizedTexts();
        }
        else if (change.Property == TargetsProperty)
        {
            // Unsubscribe from old collection changes
            if (_previousTargets is INotifyCollectionChanged oldNotify)
            {
                oldNotify.CollectionChanged -= OnTargetsCollectionChanged;
            }
            
            // Subscribe to new collection changes
            if (change.NewValue is INotifyCollectionChanged newNotify)
            {
                newNotify.CollectionChanged += OnTargetsCollectionChanged;
            }
            _previousTargets = change.NewValue as IEnumerable;
            ResetOwnedProvider();
            
            InitializeProvider();
            BuildUI();
        }
    }
    
    private void OnTargetsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        ResetOwnedProvider();
        InitializeProvider();

        if (_formScrollViewer is not null)
            BuildUI();
    }

    private void ResetOwnedProvider()
    {
        if (!_ownsReflectionProvider && !_ownsGeneratedProvider && !_usesRegistryProvider) return;
        if (_ownsGeneratedProvider || _usesRegistryProvider) _accessor = PropertyAccessor;
        _effectiveProvider = null;
        _ownsReflectionProvider = _ownsGeneratedProvider = _usesRegistryProvider = false;
    }

    private void InitializeProvider()
    {
        if (_effectiveProvider is not null || Targets is null || Targets is ICollection { Count: 0 }) return;

        // 1. Priority: Global Aot Registry (Zero-code AOT support)
        if (AutoSettingUI.Core.Registry.AotSettingRegistry.Provider is { } registeredProvider &&
            Targets.Cast<object?>().Any(target => target is not null && registeredProvider.HasDescriptor(target.GetType())))
        {
            var scoped = new FallbackSettingProvider(registeredProvider, AutoSettingUI.Core.Registry.AotSettingRegistry.Accessor, Targets);
            _effectiveProvider = scoped;
            _accessor = scoped;
            _usesRegistryProvider = true;
            return;
        }

        // 2. Injected accessor that is also a provider
        if (_accessor is ISettingDescriptorProvider accessorProvider)
        {
            _effectiveProvider = accessorProvider;
            return;
        }

        if (_accessor is null)
        {
            _accessor = TryCreateGeneratedProvider(Targets);
            if (_accessor is ISettingDescriptorProvider genProvider)
            {
                var scoped = new FallbackSettingProvider(genProvider, _accessor, Targets);
                _effectiveProvider = scoped;
                _accessor = scoped;
                _ownsGeneratedProvider = true;
                return;
            }
        }

        // Fallback to reflection-based provider (non-AOT)
        var reflProvider = new ReflectionSettingDescriptorProvider();
        _effectiveProvider = reflProvider;
        _ownsReflectionProvider = true;
        _accessor ??= new ReflectionPropertyAccessor();

        if (Targets is not null)
        {
            foreach (var target in Targets)
            {
                if (target is not null)
                    reflProvider.RegisterType(target.GetType());
            }
        }
    }

    /// <summary>
    /// Tries to create the source-generated provider via reflection.
    /// This allows AOT-compatible usage without explicit reference to generated code.
    /// </summary>
    private static IPropertyValueAccessor? TryCreateGeneratedProvider(IEnumerable targets)
    {
        try
        {
            // Look for the generated provider in all loaded assemblies
            foreach (var assembly in targets.Cast<object?>().Where(x => x is not null).Select(x => x!.GetType().Assembly).Distinct())
            {
                var providerType = assembly.GetType("AutoSettingUI.Generated.GeneratedSettingProvider");
                if (providerType is not null)
                {
                    var instance = Activator.CreateInstance(providerType);
                    if (instance is IPropertyValueAccessor accessor)
                        return accessor;
                }
            }
        }
        catch
        {
            // Ignore errors and fall back to reflection
        }
        return null;
    }

    private void OnNavigationSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_navigationTree?.SelectedItem is NavigationNode node)
        {
            ScrollToSection(node.SectionId);
        }
    }

    private void ScrollToSection(string sectionId)
    {
        if (_formScrollViewer is null) return;
        
        // O(1) lookup using the dictionary
        if (_sectionControlMap.TryGetValue(sectionId, out var control))
        {
            control.BringIntoView();
        }
    }

    private void BuildUI()
    {
        if (_formScrollViewer is null) return;

        BuildForm();
        
        // Always reset ItemsSource to ensure TreeView refreshes properly
        if (_navigationTree is not null)
        {
            _navigationTree.ItemsSource = null;
            _navigationTree.ItemsSource = _navigationNodes;
        }
    }

    private void BuildForm()
    {
        if (_formScrollViewer is null) return;

        // Unsubscribe from old targets
        foreach (var target in _subscribedTargets)
        {
            target.PropertyChanged -= OnTargetPropertyChanged;
        }
        _subscribedTargets.Clear();
        foreach (var cleanup in _controlCleanup.ToArray()) cleanup();
        _controlCleanup.Clear();
        foreach (var binding in _targetBindings) binding.Dispose();
        _targetBindings.Clear();

        // Clear previous data
        _navigationNodes.Clear();
        _sectionControlMap.Clear();
        _commands.Clear();
        _readOnlyControls.Clear();
        _visibilityControls.Clear();
        _localizedTextBlocks.Clear();
        _localizedPlaceholders.Clear();
        _valueControls.Clear();

        if (Targets is null || _effectiveProvider is null)
        {
            _formScrollViewer.Content = null;
            return;
        }

        var formPanel = new StackPanel
        {
            Margin = new Thickness(15)
        };

        int classIndex = 0;

        // Add title if set
        if (!string.IsNullOrEmpty(Title))
        {
            var titleBlock = new TextBlock
            {
                Text = Title,
                FontSize = 24,
                FontWeight = FontWeight.Bold,
                Margin = new Thickness(0, 0, 0, 25)
            };
            formPanel.Children.Add(titleBlock);
        }

        // Process each target object in the collection
        foreach (var target in Targets)
        {
            if (target is null) continue;

            // Subscribe to PropertyChanged events for command refresh
            if (target is INotifyPropertyChanged notifyTarget)
            {
                notifyTarget.PropertyChanged += OnTargetPropertyChanged;
                _subscribedTargets.Add(notifyTarget);
            }

            var descriptor = _effectiveProvider?.GetDescriptor(target.GetType());
            if (descriptor is null) continue;

            var classSectionId = $"class_{classIndex}";
            
            // Create navigation node for this class
            var headerTitle = descriptor.MainHeader ?? descriptor.DisplayName;
            var headerTitleKey = descriptor.UseMainHeaderKey ? descriptor.MainHeader : null;
            
            if (!string.IsNullOrEmpty(headerTitleKey) && LocalizationService != null)
            {
                var localized = LocalizationService.GetString(headerTitleKey);
                if (!string.IsNullOrEmpty(localized))
                {
                    headerTitle = localized;
                }
            }
            
            var navNode = new NavigationNode(
                headerTitle,
                null, // icon
                classSectionId,
                descriptor,
                target,
                headerTitleKey);
            _navigationNodes.Add(navNode);

            // Create class-level form section
            var classHeader = CreateSectionHeader(headerTitle, classSectionId, true, descriptor.UseMainHeaderKey ? descriptor.MainHeader : null);
            formPanel.Children.Add(classHeader);

            // Add CardBorder container for section content
            var contentCard = new Border
            {
                Margin = new Thickness(0, 0, 0, 20),
                Padding = new Thickness(20),
                BorderBrush = Brushes.LightGray,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4)
            };

            var contentPanel = new StackPanel
            {
                Spacing = 5
            };

            // Direct properties
            foreach (var prop in descriptor.Properties)
            {
                contentPanel.Children.Add(CreatePropertyControl(prop, target));
            }

            // Subsections
            int subIndex = 0;
            foreach (var subSection in descriptor.SubSections)
            {
                var subSectionId = $"{classSectionId}_sub_{subIndex}";
                var subTitleKey = subSection.UseTitleKey ? subSection.Title : null;
                var subTitle = subSection.Title;
                
                if (!string.IsNullOrEmpty(subTitleKey) && LocalizationService != null)
                {
                    var localized = LocalizationService.GetString(subTitleKey);
                    if (!string.IsNullOrEmpty(localized))
                    {
                        subTitle = localized;
                    }
                }
                
                // Create navigation child node for subsection
                var subNavNode = new NavigationNode(
                    subTitle,
                    subIndex,
                    subSectionId,
                    subSection,
                    navNode,
                    subTitleKey);
                navNode.Children.Add(subNavNode);

                // Create subsection header
                var subHeader = CreateSectionHeader(subSection.Title, subSectionId, false, subSection.UseTitleKey ? subSection.Title : null);
                contentPanel.Children.Add(subHeader);

                foreach (var prop in subSection.Properties)
                {
                    contentPanel.Children.Add(CreatePropertyControl(prop, target));
                }
                
                subIndex++;
            }

            contentCard.Child = contentPanel;
            formPanel.Children.Add(contentCard);
            
            classIndex++;
        }

        _formScrollViewer.Content = formPanel;
        UpdateLocalizedTexts();
    }

    private global::Avalonia.Controls.Control CreateSectionHeader(string title, string sectionId, bool isMainHeader, string? titleKey = null)
    {
        var displayText = title;
        
        if (!string.IsNullOrEmpty(titleKey) && LocalizationService != null)
        {
            var localized = LocalizationService.GetString(titleKey);
            if (!string.IsNullOrEmpty(localized))
            {
                displayText = localized;
            }
        }
        
        var textBlock = new TextBlock 
        { 
            Text = displayText
        };
        textBlock.Classes.Add(isMainHeader ? "main-header" : "sub-header");
        
        if (!string.IsNullOrEmpty(titleKey))
        {
            _localizedTextBlocks.Add((textBlock, titleKey, title));
        }
        
        _sectionControlMap[sectionId] = textBlock;
        
        return textBlock;
    }

    private global::Avalonia.Controls.Control CreatePropertyControl(Core.Models.PropertyDescriptor prop, object target)
    {
        var panel = new global::Avalonia.Controls.Grid 
        { 
            Margin = new Thickness(0, 5, 0, 5)
        };
        
        panel.ColumnDefinitions.Add(new global::Avalonia.Controls.ColumnDefinition 
        { 
            Width = new global::Avalonia.Controls.GridLength(150) 
        });
        panel.ColumnDefinitions.Add(new global::Avalonia.Controls.ColumnDefinition 
        { 
            Width = new global::Avalonia.Controls.GridLength(1, global::Avalonia.Controls.GridUnitType.Star) 
        });

        // Label
        var labelText = prop.DisplayName;
        if (prop.UseDisplayNameKey && !string.IsNullOrEmpty(prop.DisplayNameKey) && LocalizationService != null)
        {
            var localized = LocalizationService.GetString(prop.DisplayNameKey);
            if (!string.IsNullOrEmpty(localized))
            {
                labelText = localized;
            }
        }
        
        var label = new TextBlock 
        { 
            Text = labelText
        };
        label.Classes.Add("label");
        
        if (prop.UseDisplayNameKey)
        {
            _localizedTextBlocks.Add((label, prop.DisplayNameKey, prop.DisplayName));
        }
        
        global::Avalonia.Controls.Grid.SetColumn(label, 0);
        panel.Children.Add(label);

        // Control
        global::Avalonia.Controls.Control? control = null;

        if (!string.IsNullOrEmpty(prop.CustomControlBinding))
        {
            var controlType = ResolveType(prop.CustomControlBinding);
            if (controlType != null)
            {
                if (!string.IsNullOrEmpty(prop.CustomControlFactoryMethod))
                {
                    // First, try to find the factory method on the control type (static)
                    var method = controlType.GetMethod(prop.CustomControlFactoryMethod,
                        System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
                    if (method != null)
                        control = TryInvokeFactoryMethod(method, null, prop.PropertyType);
                    else
                    {
                        // Then, try to find the factory method on the target/settings class (static or instance)
                        var targetType = target.GetType();
                        method = targetType.GetMethod(prop.CustomControlFactoryMethod,
                            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
                        if (method != null)
                            control = TryInvokeFactoryMethod(method, null, prop.PropertyType);
                        else
                        {
                            // Try instance method
                            method = targetType.GetMethod(prop.CustomControlFactoryMethod,
                                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public);
                            if (method != null)
                                control = TryInvokeFactoryMethod(method, target, prop.PropertyType);
                            else
                            {
                                // Try to find the factory method on an attribute type
                                control = TryCreateControlFromAttribute(prop, target);
                            }
                        }
                    }
                }
                control ??= TryCreateControlInstance(controlType);

                if (control != null && !string.IsNullOrEmpty(prop.CustomControlBindingProperty))
                {
                    var propertyField = controlType.GetField(
                        prop.CustomControlBindingProperty + "Property",
                        System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.FlattenHierarchy);
                    if (propertyField?.GetValue(null) is AvaloniaProperty avaloniaProperty)
                        BindTargetProperty(control, avaloniaProperty, prop, target);
                }
            }
        }

        // If still no control but there's a factory method, try attributes anyway (case where controlType was null)
        if (control == null && !string.IsNullOrEmpty(prop.CustomControlFactoryMethod))
        {
            control = TryCreateControlFromAttribute(prop, target);
        }

        if (control == null)
        {
            // Try extended controls from core attributes
            control = CreateExtendedControl(prop, target);
        }

        if (control == null)
        {
            // Handle delegate types (Action, Func, etc.) - create a button
            if (prop.IsDelegate)
            {
                control = CreateDelegateControl(prop, target);
            }
            // Handle collection types
            else if (prop.IsCollection)
            {
                control = CreateCollectionControl(prop, target);
            }
            else if (prop.IsEnum && prop.EnumValues != null)
            {
                var currentValue = _accessor?.GetValue(target, prop.PropertyName)?.ToString();
                var isReadOnly = IsEffectivelyReadOnly(prop, target);
                var comboBox = new ComboBox
                {
                    ItemsSource = prop.EnumValues,
                    SelectedItem = currentValue,
                    HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Stretch,
                    IsEnabled = !isReadOnly
                };
                EventHandler<SelectionChangedEventArgs> selectionChanged = (s, e) =>
                {
                    if (comboBox.SelectedItem is string selectedValue && _accessor != null)
                    {
                        var parsedValue = _accessor.GetEnumValue(prop.PropertyType, selectedValue);
                        if (parsedValue != null && !Equals(_accessor.GetValue(target, prop.PropertyName), parsedValue))
                        {
                            _accessor.SetValue(target, prop.PropertyName, parsedValue);
                        }
                    }
                };
                comboBox.SelectionChanged += selectionChanged;
                _controlCleanup.Add(() => comboBox.SelectionChanged -= selectionChanged);
                _valueControls.Add((comboBox, prop.PropertyName, target, (ctrl, value) =>
                    ((ComboBox)ctrl).SelectedItem = value?.ToString()));

                // Track dynamic ReadOnly controls for refresh
                if (prop.IsReadOnlyDynamic && !string.IsNullOrEmpty(prop.ReadOnlyMethodName))
                {
                    _readOnlyControls.Add((comboBox, () => IsEffectivelyReadOnly(prop, target)));
                }

                control = comboBox;
            }
            else if (prop.PropertyTypeName == "System.Boolean" || prop.PropertyTypeName == "bool")
            {
                var currentValue = _accessor?.GetValue(target, prop.PropertyName);
                var isReadOnly = IsEffectivelyReadOnly(prop, target);
                var toggleSwitch = new ToggleSwitch
                {
                    IsChecked = currentValue is bool b ? b : false,
                    //Content = prop.DisplayName,
                    IsEnabled = !isReadOnly
                };
                EventHandler<global::Avalonia.Interactivity.RoutedEventArgs> checkedChanged = (s, e) =>
                {
                    var value = toggleSwitch.IsChecked ?? false;
                    if (_accessor != null && !Equals(_accessor.GetValue(target, prop.PropertyName), value))
                        _accessor.SetValue(target, prop.PropertyName, value);
                };
                toggleSwitch.IsCheckedChanged += checkedChanged;
                _controlCleanup.Add(() => toggleSwitch.IsCheckedChanged -= checkedChanged);
                _valueControls.Add((toggleSwitch, prop.PropertyName, target, (ctrl, value) =>
                    ((ToggleSwitch)ctrl).IsChecked = value is bool flag && flag));
                
                // Track dynamic ReadOnly controls for refresh
                if (prop.IsReadOnlyDynamic && !string.IsNullOrEmpty(prop.ReadOnlyMethodName))
                {
                    _readOnlyControls.Add((toggleSwitch, () => IsEffectivelyReadOnly(prop, target)));
                }

                control = toggleSwitch;
            }
            else
            {

                
                if (control == null)
                    control = CreateTextBoxWithFeatures(prop, target);
            }
        }

        if (control != null)
        {
            if (prop.IsNumericUpDown)
                ApplyNumericUpDownSettings(control, prop);
            ApplyControlAttributes(control, prop, target);
            global::Avalonia.Controls.Grid.SetColumn(control, 1);
            panel.Children.Add(control);
        }

        // Handle dynamic visibility
        if (prop.IsHideDynamic && !string.IsNullOrEmpty(prop.HideMethodName))
        {
            panel.IsVisible = !IsPropertyHidden(prop, target);
            _visibilityControls.Add((panel, () => !IsPropertyHidden(prop, target)));
        }

        return panel;
    }

    #region Delegate (Command) Controls

    /// <summary>
    /// Creates a button control for delegate properties (Action, Func, etc.).
    /// </summary>
    private global::Avalonia.Controls.Control CreateDelegateControl(Core.Models.PropertyDescriptor prop, object target)
    {
        var button = new Button
        {
            Content = prop.DisplayName,
            HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Left,
            Padding = new Thickness(15, 5, 15, 5),
            MinWidth = 80
        };

        // Get the delegate value
        var delegateValue = _accessor?.GetValue(target, prop.PropertyName) as Delegate;

        // Use Click event instead of Command for better async support
        EventHandler<global::Avalonia.Interactivity.RoutedEventArgs> click = (s, e) =>
        {
            if (delegateValue != null)
            {
                delegateValue.DynamicInvoke();
            }
        };
        button.Click += click;
        _controlCleanup.Add(() => button.Click -= click);

        // Determine if button has dynamic CanExecute condition
        var hasCanExecuteCondition = !string.IsNullOrEmpty(prop.CanExecuteMethodName) ||
                                      prop.IsReadOnlyDynamic ||
                                      prop.IsReadOnly;

        if (hasCanExecuteCondition)
        {
            // Set initial enabled state
            button.IsEnabled = CanExecuteDelegate(prop, target);

            // Track button for dynamic IsEnabled updates (similar to ReadOnly controls)
            // Note: For buttons, we use the inverse logic: CanExecute returns true when enabled
            _readOnlyControls.Add((button, () => !CanExecuteDelegate(prop, target)));
        }

        return button;
    }

    /// <summary>
    /// Determines if a delegate is async (returns Task).
    /// </summary>
    private bool IsAsyncDelegate(Core.Models.PropertyDescriptor prop, Delegate? delegateValue)
    {
        if (delegateValue == null) return false;
        
        var method = delegateValue.Method;
        return method.ReturnType == typeof(Task) || 
               method.ReturnType == typeof(ValueTask) ||
               (method.ReturnType.IsGenericType && method.ReturnType.GetGenericTypeDefinition() == typeof(Task<>));
    }

    /// <summary>
    /// Executes a delegate, handling async delegates properly.
    /// </summary>
    private void ExecuteDelegate(Delegate? delegateValue, bool isAsync)
    {
        if (delegateValue == null) return;

        if (isAsync)
        {
            // Execute async and handle exceptions
            _ = ExecuteAsync(delegateValue);
        }
        else
        {
            delegateValue.DynamicInvoke();
        }
    }

    /// <summary>
    /// Executes an async delegate.
    /// </summary>
    private async Task ExecuteAsync(Delegate delegateValue)
    {
        try
        {
            var result = delegateValue.DynamicInvoke();
            if (result is Task task)
            {
                await task;
            }
            else if (result is ValueTask valueTask)
            {
                await valueTask;
            }
        }
        catch (Exception ex)
        {
            // Log or handle exception
            System.Diagnostics.Debug.WriteLine($"Async delegate error: {ex}");
        }
    }

    /// <summary>
    /// Determines if a delegate command can execute.
    /// </summary>
    private bool CanExecuteDelegate(Core.Models.PropertyDescriptor prop, object target)
    {
        // If CanExecuteMethodName is specified, call that method
        if (!string.IsNullOrEmpty(prop.CanExecuteMethodName))
        {
            var method = target.GetType().GetMethod(prop.CanExecuteMethodName, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
            if (method != null)
            {
                var result = method.IsStatic
                    ? method.Invoke(null, null)
                    : method.Invoke(target, null);
                return result is bool b && b;
            }
        }

        // If ReadOnly is specified, use that
        if (prop.IsReadOnlyDynamic && !string.IsNullOrEmpty(prop.ReadOnlyMethodName))
        {
            return !IsEffectivelyReadOnly(prop, target);
        }

        // Default: always can execute
        return !prop.IsReadOnly;
    }

    #endregion

    #region Attribute Helpers

    /// <summary>
    /// Gets the PropertyInfo for a property from the target object.
    /// </summary>
    private PropertyInfo? GetPropertyInfo(object target, string propertyName)
    {
        return target.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
    }

    /// <summary>
    /// Applies layout, placeholder, and description attributes to a control.
    /// </summary>
    private void ApplyControlAttributes(global::Avalonia.Controls.Control control, Core.Models.PropertyDescriptor prop, object target)
    {
        // Apply layout from pre-generated PropertyDescriptor (AOT-safe)
        ApplyLayoutFromDescriptor(control, prop);

        // Apply placeholder to TextBox
        if (control is TextBox textBox && !string.IsNullOrEmpty(prop.PlaceholderText))
        {
            textBox.Watermark = prop.PlaceholderText;
        }

        // Apply description (tooltip)
        if (!string.IsNullOrEmpty(prop.DescriptionText))
        {
            ToolTip.SetTip(control, prop.DescriptionText);
        }

        // Handle dynamic ReadOnly for ControlBinding controls
        if (prop.IsReadOnlyDynamic && !string.IsNullOrEmpty(prop.ReadOnlyMethodName))
        {
            var isReadOnly = IsEffectivelyReadOnly(prop, target);
            if (control is TextBox tb)
            {
                tb.IsReadOnly = isReadOnly;
            }
            else if (control is global::Avalonia.Controls.Primitives.ToggleButton toggleButton)
            {
                toggleButton.IsEnabled = !isReadOnly;
            }
            else if (control is CheckBox checkBox)
            {
                checkBox.IsEnabled = !isReadOnly;
            }
            else if (control is ComboBox comboBox)
            {
                comboBox.IsEnabled = !isReadOnly;
            }
            else if (control is global::Ursa.Controls.NumericUpDown numericUpDown)
            {
                numericUpDown.IsEnabled = !isReadOnly;
            }
            else
            {
                control.IsEnabled = !isReadOnly;
            }
            
            _readOnlyControls.Add((control, () => IsEffectivelyReadOnly(prop, target)));
        }

        // Fix for TagInput: prevent infinite width constraint crash
        // TagInputPanel.MeasureOverride() doesn't handle infinite width correctly
        if (control is global::Ursa.Controls.TagInput tagInput)
        {
            tagInput.MaxWidth = 800;
            tagInput.HorizontalAlignment = HorizontalAlignment.Stretch;
        }
    }

    /// <summary>
    /// Applies layout properties from PropertyDescriptor (AOT-safe, no reflection).
    /// </summary>
    private static void ApplyLayoutFromDescriptor(global::Avalonia.Controls.Control control, Core.Models.PropertyDescriptor prop)
    {
        if (!double.IsNaN(prop.LayoutWidth)) control.Width = prop.LayoutWidth;
        if (!double.IsNaN(prop.LayoutHeight)) control.Height = prop.LayoutHeight;
        if (!double.IsNaN(prop.LayoutMinWidth)) control.MinWidth = prop.LayoutMinWidth;
        if (!double.IsNaN(prop.LayoutMinHeight)) control.MinHeight = prop.LayoutMinHeight;
        if (!double.IsNaN(prop.LayoutMaxWidth)) control.MaxWidth = prop.LayoutMaxWidth;
        if (!double.IsNaN(prop.LayoutMaxHeight)) control.MaxHeight = prop.LayoutMaxHeight;

        if (!string.IsNullOrEmpty(prop.LayoutHorizontalAlignment))
            control.HorizontalAlignment = ParseHorizontalAlignment(prop.LayoutHorizontalAlignment);

        if (!string.IsNullOrEmpty(prop.LayoutVerticalAlignment))
            control.VerticalAlignment = ParseVerticalAlignment(prop.LayoutVerticalAlignment);

        if (!string.IsNullOrEmpty(prop.LayoutMargin))
            control.Margin = ParseThickness(prop.LayoutMargin);

        if (!string.IsNullOrEmpty(prop.LayoutPadding))
        {
            var padding = ParseThickness(prop.LayoutPadding);
            if (control is ContentControl contentControl)
                contentControl.Padding = padding;
            else if (control is Decorator decorator)
                decorator.Padding = padding;
        }
    }

    private static HorizontalAlignment ParseHorizontalAlignment(string? value)
        => value?.ToLowerInvariant() switch
        {
            "left" => HorizontalAlignment.Left,
            "center" => HorizontalAlignment.Center,
            "right" => HorizontalAlignment.Right,
            "stretch" => HorizontalAlignment.Stretch,
            _ => HorizontalAlignment.Stretch
        };

    private static VerticalAlignment ParseVerticalAlignment(string? value)
        => value?.ToLowerInvariant() switch
        {
            "top" => VerticalAlignment.Top,
            "center" => VerticalAlignment.Center,
            "bottom" => VerticalAlignment.Bottom,
            "stretch" => VerticalAlignment.Stretch,
            _ => VerticalAlignment.Stretch
        };

    private static Thickness ParseThickness(string? value)
    {
        if (string.IsNullOrEmpty(value)) return new Thickness(0);

        var parts = value.Split(',').Select(p => p.Trim()).ToArray();

        if (parts.Length == 1 && double.TryParse(parts[0], out var uniform))
            return new Thickness(uniform);

        if (parts.Length == 4 &&
            double.TryParse(parts[0], out var left) &&
            double.TryParse(parts[1], out var top) &&
            double.TryParse(parts[2], out var right) &&
            double.TryParse(parts[3], out var bottom))
            return new Thickness(left, top, right, bottom);

        return new Thickness(0);
    }

    /// <summary>
    /// Creates a TextBox with password support and validation.
    /// </summary>
    private global::Avalonia.Controls.Control CreateTextBoxWithFeatures(Core.Models.PropertyDescriptor prop, object target)
    {
        var isReadOnly = IsEffectivelyReadOnly(prop, target);
        var propertyInfo = GetPropertyInfo(target, prop.PropertyName);
        
        // Check for PasswordAttribute
        var passwordAttr = propertyInfo?.GetCustomAttribute<PasswordAttribute>();
        var isPassword = prop.IsPassword ||
            passwordAttr != null ||
            prop.PropertyName.ToLowerInvariant().Contains("password") ||
            prop.PropertyName.ToLowerInvariant().Contains("pwd");
        
        var textBox = new TextBox
        {
            Text = _accessor?.GetValue(target, prop.PropertyName)?.ToString() ?? "",
            IsReadOnly = isReadOnly
        };

        // Track control for value updates when property changes
        _valueControls.Add((textBox, prop.PropertyName, target, (ctrl, val) =>
        {
            if (ctrl is TextBox tb)
                tb.Text = val?.ToString() ?? "";
        }));

        // Apply placeholder if specified
        if (!string.IsNullOrEmpty(prop.PlaceholderText))
        {
            textBox.Watermark = prop.PlaceholderText;
            
            if (prop.UsePlaceholderKey)
            {
                _localizedPlaceholders.Add((textBox, prop.PlaceholderKey, prop.PlaceholderText));
            }
        }

        // Apply password masking if needed
        if (isPassword)
        {
            textBox.PasswordChar = passwordAttr?.MaskChar ?? prop.PasswordMaskChar;
        }

        // Track dynamic ReadOnly controls for refresh
        if (prop.IsReadOnlyDynamic && !string.IsNullOrEmpty(prop.ReadOnlyMethodName))
        {
            _readOnlyControls.Add((textBox, () => IsEffectivelyReadOnly(prop, target)));
        }

        // Helper function to convert and set value
        void SetConvertedValue(string? textValue)
        {
            try
            {
                var propType = propertyInfo?.PropertyType ?? Type.GetType(prop.PropertyTypeName);
                if (propType == null) return;

                if (propType == typeof(string))
                {
                    var convertedValue = textValue ?? "";
                    if (_accessor != null && !Equals(_accessor.GetValue(target, prop.PropertyName), convertedValue))
                        _accessor.SetValue(target, prop.PropertyName, convertedValue);
                }
                else if (!string.IsNullOrEmpty(textValue))
                {
                    var convertedValue = Convert.ChangeType(textValue, propType);
                    if (_accessor != null && !Equals(_accessor.GetValue(target, prop.PropertyName), convertedValue))
                        _accessor.SetValue(target, prop.PropertyName, convertedValue);
                }
            }
            catch { /* Ignore conversion errors */ }
        }

        // Add validation if attributes exist
        EventHandler<TextChangedEventArgs> textChanged;
        if (propertyInfo != null && ControlLayoutHelper.GetValidations(propertyInfo).Length > 0)
        {
            textChanged = (s, e) =>
            {
                var newValue = textBox.Text;
                if (ControlLayoutHelper.ValidateAndUpdateVisual(textBox, newValue, propertyInfo, target))
                {
                    SetConvertedValue(newValue);
                }
            };
        }
        else
        {
            textChanged = (s, e) =>
            {
                SetConvertedValue(textBox.Text);
            };
        }

        textBox.TextChanged += textChanged;
        _controlCleanup.Add(() => textBox.TextChanged -= textChanged);

        return textBox;
    }

    #endregion

    #region Collection Controls

    /// <summary>
    /// Creates a control for editing collection properties.
    /// </summary>
    private global::Avalonia.Controls.Control CreateCollectionControl(Core.Models.PropertyDescriptor prop, object target)
    {
        // Check if a custom editor is specified
        if (!string.IsNullOrEmpty(prop.CollectionEditorTypeName))
        {
            return CreateCustomCollectionEditor(prop, target);
        }

        // Default collection editor
        return CreateDefaultCollectionEditor(prop, target);
    }

    /// <summary>
    /// Creates a custom collection editor.
    /// </summary>
    private global::Avalonia.Controls.Control CreateCustomCollectionEditor(Core.Models.PropertyDescriptor prop, object target)
    {
        var editorType = ResolveType(prop.CollectionEditorTypeName!);
        if (editorType == null)
            return CreateDefaultCollectionEditor(prop, target);

        global::Avalonia.Controls.Control? editor = null;

        // Try factory method first
        if (!string.IsNullOrEmpty(prop.CollectionEditorFactoryMethod))
        {
            var method = editorType.GetMethod(prop.CollectionEditorFactoryMethod, BindingFlags.Static | BindingFlags.Public);
            if (method != null)
                editor = TryInvokeFactoryMethod(method, null, prop.PropertyType);
        }

        // Try to create instance
        editor ??= TryCreateControlInstance(editorType);

        if (editor != null)
        {
            if (editor is global::Avalonia.Controls.Control control)
            {
                // Set the collection as DataContext for binding
                control.DataContext = _accessor?.GetValue(target, prop.PropertyName);
            }
            return editor;
        }

        return CreateDefaultCollectionEditor(prop, target);
    }

    /// <summary>
    /// Creates a default collection editor with add/remove/reorder capabilities.
    /// </summary>
    private global::Avalonia.Controls.Control CreateDefaultCollectionEditor(Core.Models.PropertyDescriptor prop, object target)
    {
        var elementType = GetElementTypeFromName(prop.CollectionElementTypeName);
        var collection = _accessor?.GetValue(target, prop.PropertyName) as IList;
        
        var propInfo = target.GetType().GetProperty(prop.PropertyName);
        if (elementType == null && collection != null)
        {
            elementType = GetCollectionElementType(collection.GetType());
        }
        if (elementType == null && propInfo != null)
        {
            elementType = GetCollectionElementType(propInfo.PropertyType);
        }
        if (collection == null)
        {
            if (propInfo != null && propInfo.CanWrite)
            {
                var listType = typeof(List<>).MakeGenericType(elementType ?? typeof(object));
                collection = (IList?)Activator.CreateInstance(listType);
                propInfo.SetValue(target, collection);
            }
        }

        var panel = new StackPanel();

        // Items list
        var listBox = new ListBox
        {
            MinHeight = 80,
            MaxHeight = 250,
            Margin = new Thickness(0, 0, 0, 10),
            ItemsSource = collection as IEnumerable,
            SelectionMode = SelectionMode.Single
        };

        EventHandler<ContainerClearingEventArgs> containerClearing = (s, e) =>
        {
            var container = e.Container;
            var data = container.DataContext;
            if (data is null) return;
            foreach (var descendant in container.GetVisualDescendants().OfType<Control>().ToArray())
            {
                if (ReferenceEquals(descendant.DataContext, data)) descendant.DataContext = null;
                if (descendant is ContentPresenter presenter && ReferenceEquals(presenter.Content, data)) presenter.Content = null;
            }
            container.DataContext = null;
            if (container is ContentControl content && ReferenceEquals(content.Content, data)) content.Content = null;
        };
        listBox.ContainerClearing += containerClearing;
        _controlCleanup.Add(() => listBox.ContainerClearing -= containerClearing);

        // Bind SelectedItem if SelectedItemProperty is specified
        if (!string.IsNullOrEmpty(prop.CollectionSelectedItemProperty))
        {
            var selectedItemProp = target.GetType().GetProperty(prop.CollectionSelectedItemProperty);
            if (selectedItemProp != null)
            {
                EventHandler<SelectionChangedEventArgs> selectedChanged = (s, e) =>
                {
                    var item = listBox.SelectedItem;
                    if (item != null)
                    {
                        try
                        {
                            selectedItemProp.SetValue(target, item);
                        }
                        catch
                        {
                        }
                    }
                };
                listBox.SelectionChanged += selectedChanged;
                _controlCleanup.Add(() => listBox.SelectionChanged -= selectedChanged);
            }
        }

        _controlCleanup.Add(() =>
        {
            var descendants = listBox.GetVisualDescendants().OfType<Control>().ToArray();
            foreach (var descendant in descendants)
            {
                if (descendant.DataContext is { } data && collection?.Contains(data) == true)
                    descendant.DataContext = null;
                if (descendant is ContentPresenter presenter && presenter.Content is { } item && collection?.Contains(item) == true)
                    presenter.Content = null;
            }
            listBox.ItemsSource = null;
            listBox.ItemTemplate = null;
        });
        if (elementType != null)
        {
            listBox.ItemTemplate = CreateCollectionItemTemplate(elementType, prop.CollectionAllowEditItems);
        }

        panel.Children.Add(listBox);

        // Button panel
        var buttonPanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8
        };

        // Add button
        if (prop.CollectionAllowAdd)
        {
            var addBtn = new Button
            {
                Content = "+",
                Width = 30,
                Height = 30,
                MinWidth = 0,
                MinHeight = 0,
                FontSize = 18,
                FontWeight = FontWeight.Bold,
                Padding = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            ToolTip.SetTip(addBtn, "Add item");
            EventHandler<global::Avalonia.Interactivity.RoutedEventArgs> addBtnClick = (s, e) =>
            {
                if (collection != null)
                {
                    try
                    {
                        object? newItem;
                        if (elementType == null)
                        {
                            newItem = null;
                        }
                        else if (elementType.IsValueType)
                        {
                            newItem = Activator.CreateInstance(elementType);
                        }
                        else if (elementType == typeof(string))
                        {
                            newItem = "";
                        }
                        else if (elementType.GetConstructor(Type.EmptyTypes) != null)
                        {
                            newItem = Activator.CreateInstance(elementType);
                        }
                        else
                        {
                            var ctor = elementType.GetConstructors().FirstOrDefault();
                            if (ctor != null)
                            {
                                var parameters = ctor.GetParameters();
                                var args = new object?[parameters.Length];
                                for (int i = 0; i < parameters.Length; i++)
                                {
                                    args[i] = parameters[i].ParameterType.IsValueType
                                        ? Activator.CreateInstance(parameters[i].ParameterType)
                                        : null;
                                }
                                newItem = ctor.Invoke(args);
                            }
                            else newItem = null;
                        }

                        if (newItem != null || (elementType != null && elementType.IsValueType))
                        {
                            collection.Add(newItem);
                            // Refresh
                            listBox.ItemsSource = null;
                            listBox.ItemsSource = collection as IEnumerable;
                        }
                    }
                    catch { }
                }
            };
            addBtn.Click += addBtnClick;
            _controlCleanup.Add(() => addBtn.Click -= addBtnClick);
            buttonPanel.Children.Add(addBtn);
        }

        // Remove button
        if (prop.CollectionAllowRemove)
        {
            var removeBtn = new Button
            {
                Content = "-",
                Width = 30,
                Height = 30,
                MinWidth = 0,
                MinHeight = 0,
                FontSize = 18,
                FontWeight = FontWeight.Bold,
                Padding = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            ToolTip.SetTip(removeBtn, "Remove selected item");
            EventHandler<global::Avalonia.Interactivity.RoutedEventArgs> removeBtnClick = (s, e) =>
            {
                if (listBox.SelectedItem != null && collection != null)
                {
                    collection.Remove(listBox.SelectedItem);
                    listBox.ItemsSource = null;
                    listBox.ItemsSource = collection as IEnumerable;
                }
            };
            removeBtn.Click += removeBtnClick;
            _controlCleanup.Add(() => removeBtn.Click -= removeBtnClick);
            buttonPanel.Children.Add(removeBtn);
        }

        // Move up/down buttons
        if (prop.CollectionAllowReorder)
        {
            var upBtn = new Button 
            { 
                Content = "↑", 
                Width = 30, 
                Height = 30,
                MinWidth = 0,
                MinHeight = 0,
                FontSize = 18,
                FontWeight = FontWeight.Bold,
                Padding = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            ToolTip.SetTip(upBtn, "Move up");
            EventHandler<global::Avalonia.Interactivity.RoutedEventArgs> upBtnClick = (s, e) =>
            {
                var index = listBox.SelectedIndex;
                if (index > 0 && collection != null)
                {
                    var item = collection[index];
                    collection.RemoveAt(index);
                    collection.Insert(index - 1, item);
                    listBox.SelectedIndex = index - 1;
                    listBox.ItemsSource = null;
                    listBox.ItemsSource = collection as IEnumerable;
                }
            };
            upBtn.Click += upBtnClick;
            _controlCleanup.Add(() => upBtn.Click -= upBtnClick);
            buttonPanel.Children.Add(upBtn);

            var downBtn = new Button 
            { 
                Content = "↓", 
                Width = 30, 
                Height = 30,
                MinWidth = 0,
                MinHeight = 0,
                FontSize = 18,
                FontWeight = FontWeight.Bold,
                Padding = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            ToolTip.SetTip(downBtn, "Move down");
            EventHandler<global::Avalonia.Interactivity.RoutedEventArgs> downBtnClick = (s, e) =>
            {
                var index = listBox.SelectedIndex;
                if (index >= 0 && index < collection!.Count - 1)
                {
                    var item = collection[index];
                    collection.RemoveAt(index);
                    collection.Insert(index + 1, item);
                    listBox.SelectedIndex = index + 1;
                    listBox.ItemsSource = null;
                    listBox.ItemsSource = collection as IEnumerable;
                }
            };
            downBtn.Click += downBtnClick;
            _controlCleanup.Add(() => downBtn.Click -= downBtnClick);
            buttonPanel.Children.Add(downBtn);
        }

        panel.Children.Add(buttonPanel);

        return panel;
    }

    private IDataTemplate CreateCollectionItemTemplate(Type elementType, bool allowEditItems)
    {
        return new FuncDataTemplate<object>((item, scope) =>
        {
            if (item == null) return new TextBlock { Text = "Null" };

            // Simple types
            if (elementType == typeof(string) || elementType == typeof(int) || elementType == typeof(double) ||
                elementType == typeof(float) || elementType == typeof(decimal) || elementType == typeof(bool))
            {
                if (!allowEditItems)
                {
                    var text = new TextBlock { HorizontalAlignment = HorizontalAlignment.Stretch };
                    text.DataContext = item;
                    _targetBindings.Add(text.Bind(TextBlock.TextProperty, new Binding(".") { Mode = BindingMode.OneWay }));
                    return text;
                }

                var tb = new TextBox { HorizontalAlignment = HorizontalAlignment.Stretch };
                tb.DataContext = item;
                _targetBindings.Add(tb.Bind(TextBox.TextProperty, new Binding(".") { Mode = BindingMode.TwoWay }));
                return tb;
            }

            // Complex types
            var panel = new StackPanel { Spacing = 8, Margin = new Thickness(8), DataContext = item };
            var itemBindings = new List<IDisposable>();
            void ReleaseItem()
            {
                panel.DetachedFromVisualTree -= OnDetached;
                panel.DataContext = null;
                foreach (var binding in itemBindings)
                {
                    binding.Dispose();
                    _targetBindings.Remove(binding);
                }
                itemBindings.Clear();
                _controlCleanup.Remove(ReleaseItem);
            }
            void OnDetached(object? sender, VisualTreeAttachmentEventArgs e) => ReleaseItem();
            panel.DetachedFromVisualTree += OnDetached;
            _controlCleanup.Add(ReleaseItem);
            var props = elementType.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead && p.CanWrite);

            foreach (var p in props)
            {
                var row = new global::Avalonia.Controls.Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(110)));
                row.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

                var label = new TextBlock { Text = p.Name + ":", VerticalAlignment = VerticalAlignment.Center };
                global::Avalonia.Controls.Grid.SetColumn(label, 0);

                global::Avalonia.Controls.Control editor;
                if (p.PropertyType == typeof(bool))
                {
                    var ts = new ToggleSwitch();
                    itemBindings.Add(BindCollectionProperty(ts, ToggleSwitch.IsCheckedProperty, p, item));
                    editor = ts;
                }
                else
                {
                    var tb = new TextBox { HorizontalAlignment = HorizontalAlignment.Stretch };
                    itemBindings.Add(BindCollectionProperty(tb, TextBox.TextProperty, p, item));
                    editor = tb;
                }

                if (!allowEditItems && editor is Control ctrl)
                    ctrl.IsEnabled = false;

                global::Avalonia.Controls.Grid.SetColumn(editor, 1);
                row.Children.Add(label);
                row.Children.Add(editor);
                panel.Children.Add(row);
            }

            return new Border
            {
                BorderBrush = Brushes.LightGray,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(5),
                CornerRadius = new CornerRadius(4),
                Child = panel
            };
        }, false);
    }

    private IDisposable BindCollectionProperty(Control control, AvaloniaProperty property, PropertyInfo propertyInfo, object item)
    {
        var info = new global::Avalonia.Data.Core.ClrPropertyInfo(propertyInfo.Name,
            propertyInfo.GetValue, propertyInfo.SetValue, propertyInfo.PropertyType);
        var path = new CompiledBindingPathBuilder().Property(info, (reference, p) =>
            new TargetPropertyAccessor(reference, p)).Build();
        var binding = control.Bind(property, new CompiledBindingExtension(path) { Source = item, Mode = BindingMode.TwoWay });
        _targetBindings.Add(binding);
        return binding;
    }

    #endregion

    #region ReadOnly Support

    /// <summary>
    /// Determines if a property is effectively read-only.
    /// </summary>
    private bool IsEffectivelyReadOnly(Core.Models.PropertyDescriptor prop, object target)
    {
        // If dynamic method is specified, call that
        if (prop.IsReadOnlyDynamic && !string.IsNullOrEmpty(prop.ReadOnlyMethodName))
        {
            // First try to find a method
            var method = target.GetType().GetMethod(prop.ReadOnlyMethodName, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
            if (method != null)
            {
                var result = method.IsStatic
                    ? method.Invoke(null, null)
                    : method.Invoke(target, null);
                return result is bool b && b;
            }

            // If no method found, try to find a property
            var property = target.GetType().GetProperty(prop.ReadOnlyMethodName, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
            if (property != null)
            {
                var result = property.GetMethod != null && property.GetMethod.IsStatic
                    ? property.GetValue(null)
                    : property.GetValue(target);
                return result is bool b && b;
            }
        }

        return prop.IsReadOnly;
    }

    /// <summary>
    /// Determines if a property should be hidden based on Hide attribute.
    /// </summary>
    private bool IsPropertyHidden(Core.Models.PropertyDescriptor prop, object target)
    {
        if (prop.IsHideDynamic && !string.IsNullOrEmpty(prop.HideMethodName))
        {
            // First try to find a method
            var method = target.GetType().GetMethod(prop.HideMethodName, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
            if (method != null)
            {
                var result = method.IsStatic
                    ? method.Invoke(null, null)
                    : method.Invoke(target, null);
                return result is bool b && b;
            }

            // If no method found, try to find a property
            var property = target.GetType().GetProperty(prop.HideMethodName, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
            if (property != null)
            {
                var result = property.GetMethod != null && property.GetMethod.IsStatic
                    ? property.GetValue(null)
                    : property.GetValue(target);
                return result is bool b && b;
            }
        }

        return prop.IsHidden;
    }

    /// <summary>
    /// Gets a type from its name, searching in all loaded assemblies.
    /// </summary>
    private Type? GetElementTypeFromName(string? typeName)
    {
        if (string.IsNullOrEmpty(typeName))
            return null;

        // Try direct type resolution first
        var type = Type.GetType(typeName);
        if (type is not null)
            return type;

        // Common type fallbacks
        type = typeName.ToLowerInvariant() switch
        {
            "string" => typeof(string),
            "system.string" => typeof(string),
            "int" => typeof(int),
            "system.int32" => typeof(int),
            "bool" => typeof(bool),
            "system.boolean" => typeof(bool),
            "double" => typeof(double),
            "system.double" => typeof(double),
            "float" => typeof(float),
            "system.single" => typeof(float),
            _ => null
        };
        if (type is not null) return type;

        // Search in all loaded assemblies
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            type = assembly.GetType(typeName);
            if (type is not null)
                return type;
        }

        return null;
    }

    

    private global::Avalonia.Controls.Control? CreateExtendedControl(Core.Models.PropertyDescriptor prop, object target)
    {
        var propertyInfo = GetPropertyInfo(target, prop.PropertyName);
        if (propertyInfo == null) return null;

        var controlBindingAttr = propertyInfo.GetCustomAttribute<ControlBindingAttribute>();
        if (controlBindingAttr?.ControlType == null) return null;

        var isReadOnly = IsEffectivelyReadOnly(prop, target);
        var controlType = controlBindingAttr.ControlType;

        global::Avalonia.Controls.Control? control = null;

        if (!string.IsNullOrEmpty(controlBindingAttr.FactoryMethod))
        {
            var method = controlType.GetMethod(controlBindingAttr.FactoryMethod!, 
                BindingFlags.Static | BindingFlags.Public);
            if (method != null)
                control = TryInvokeFactoryMethod(method, null, prop.PropertyType);
            
            if (control == null)
            {
                var attrMethod = controlBindingAttr.GetType().GetMethod(controlBindingAttr.FactoryMethod!, 
                    BindingFlags.Instance | BindingFlags.Public);
                if (attrMethod != null)
                    control = TryInvokeFactoryMethod(attrMethod, controlBindingAttr, prop.PropertyType);
            }
        }

        control ??= TryCreateControlInstance(controlType);

        if (control == null) return null;

        control.IsEnabled = !isReadOnly;


        if (!string.IsNullOrEmpty(controlBindingAttr.BindingProperty))
        {
            var propertyField = controlType.GetField(
                controlBindingAttr.BindingProperty + "Property",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.FlattenHierarchy);
            
            if (propertyField?.GetValue(null) is AvaloniaProperty avaloniaProperty)
            {
                BindTargetProperty(control, avaloniaProperty, prop, target);
            }
        }

        return control;
    }

    private void BindTargetProperty(Control control, AvaloniaProperty property, Core.Models.PropertyDescriptor prop, object target)
    {
        var info = new global::Avalonia.Data.Core.ClrPropertyInfo(prop.PropertyName,
            o => _accessor?.GetValue(o, prop.PropertyName),
            (o, value) => _accessor?.SetValue(o, prop.PropertyName, value), prop.PropertyType);
        var path = new CompiledBindingPathBuilder().Property(info, (reference, propertyInfo) =>
            new TargetPropertyAccessor(reference, propertyInfo)).Build();
        _targetBindings.Add(control.Bind(property, new CompiledBindingExtension(path) { Source = target, Mode = BindingMode.TwoWay }));
    }

    private global::Avalonia.Controls.Control? TryCreateControlFromAttribute(Core.Models.PropertyDescriptor prop, object target)
    {
        var targetType = target.GetType();
        var propertyInfo = targetType.GetProperty(prop.PropertyName);
        if (propertyInfo == null) return null;

        var attributes = propertyInfo.GetCustomAttributes(true);
        foreach (var attr in attributes)
        {
            if (string.IsNullOrEmpty(prop.CustomControlFactoryMethod)) continue;

            var attrType = attr.GetType();
            // Try to find factory method with property type parameter
            var method = attrType.GetMethod(prop.CustomControlFactoryMethod, BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance);
            if (method != null)
                return TryInvokeFactoryMethod(method, attr, propertyInfo.PropertyType);
        }
        return null;
    }

    private static Type? GetCollectionElementType(Type collectionType)
    {
        if (collectionType.IsArray)
            return collectionType.GetElementType();

        if (collectionType.IsGenericType)
        {
            var genericArgs = collectionType.GetGenericArguments();
            if (genericArgs.Length > 0)
                return genericArgs[0];
        }

        foreach (var iface in collectionType.GetInterfaces())
        {
            if (iface.IsGenericType && iface.GetGenericTypeDefinition() == typeof(IEnumerable<>))
            {
                var genericArgs = iface.GetGenericArguments();
                if (genericArgs.Length > 0)
                    return genericArgs[0];
            }
        }

        return null;
    }

    /// <summary>
    /// Resolves a type from its string representation.
    /// First tries Type.GetType (works with assembly-qualified names),
    /// then searches all loaded assemblies as a fallback.
    /// </summary>
    private static Type? ResolveType(string typeName)
    {
        if (string.IsNullOrEmpty(typeName))
            return null;

        // First, try Type.GetType (works with assembly-qualified names like "Namespace.Type, Assembly")
        var type = Type.GetType(typeName);
        if (type != null)
            return type;

        // If the type name contains a comma, it's already assembly-qualified but failed to resolve
        // Try to extract just the type name and search in loaded assemblies
        var typeNamePart = typeName.Contains(',') 
            ? typeName.Substring(0, typeName.IndexOf(',')).Trim() 
            : typeName;

        // Search all loaded assemblies
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            type = assembly.GetType(typeNamePart);
            if (type != null)
                return type;
        }

        return null;
    }

    private static void ApplyNumericUpDownSettings(global::Avalonia.Controls.Control control, Core.Models.PropertyDescriptor prop)
    {
        var min = prop.NumericMinimum;
        var max = prop.NumericMaximum;
        var inc = prop.NumericIncrement;

        switch (control)
        {
            case global::Ursa.Controls.NumericIntUpDown c:
                c.Minimum = (int)min;
                c.Maximum = (int)max;
                c.Step = (int)inc;
                break;
            case global::Ursa.Controls.NumericUIntUpDown c:
                c.Minimum = (uint)Math.Max(0, min);
                c.Maximum = (uint)Math.Max(0, max);
                c.Step = (uint)Math.Max(0, inc);
                break;
            case global::Ursa.Controls.NumericDoubleUpDown c:
                c.Minimum = min;
                c.Maximum = max;
                c.Step = inc;
                break;
            case global::Ursa.Controls.NumericFloatUpDown c:
                c.Minimum = (float)min;
                c.Maximum = (float)max;
                c.Step = (float)inc;
                break;
            case global::Ursa.Controls.NumericByteUpDown c:
                c.Minimum = (byte)Math.Max(0, min);
                c.Maximum = (byte)Math.Max(0, max);
                c.Step = (byte)Math.Max(0, inc);
                break;
            case global::Ursa.Controls.NumericSByteUpDown c:
                c.Minimum = (sbyte)min;
                c.Maximum = (sbyte)max;
                c.Step = (sbyte)inc;
                break;
            case global::Ursa.Controls.NumericShortUpDown c:
                c.Minimum = (short)min;
                c.Maximum = (short)max;
                c.Step = (short)inc;
                break;
            case global::Ursa.Controls.NumericUShortUpDown c:
                c.Minimum = (ushort)Math.Max(0, min);
                c.Maximum = (ushort)Math.Max(0, max);
                c.Step = (ushort)Math.Max(0, inc);
                break;
            case global::Ursa.Controls.NumericLongUpDown c:
                c.Minimum = (long)min;
                c.Maximum = (long)max;
                c.Step = (long)inc;
                break;
            case global::Ursa.Controls.NumericULongUpDown c:
                c.Minimum = (ulong)Math.Max(0, min);
                c.Maximum = (ulong)Math.Max(0, max);
                c.Step = (ulong)Math.Max(0, inc);
                break;
        }
    }

    private static global::Avalonia.Controls.Control? TryCreateControlInstance(Type controlType)
    {
        try
        {
            var emptyCtor = controlType.GetConstructor(Type.EmptyTypes);
            if (emptyCtor != null)
                return Activator.CreateInstance(controlType) as global::Avalonia.Controls.Control;

            var fallbackCtor = controlType.GetConstructors()
                .OrderBy(c => c.GetParameters().Length)
                .FirstOrDefault();
            if (fallbackCtor == null)
                return null;

            var parameters = fallbackCtor.GetParameters();
            var args = new object?[parameters.Length];
            for (int i = 0; i < parameters.Length; i++)
            {
                var p = parameters[i];
                if (p.HasDefaultValue)
                {
                    args[i] = p.DefaultValue;
                }
                else
                {
                    args[i] = p.ParameterType.IsValueType
                        ? Activator.CreateInstance(p.ParameterType)
                        : null;
                }
            }
            return fallbackCtor.Invoke(args) as global::Avalonia.Controls.Control;
        }
        catch
        {
            return null;
        }
    }

    private static global::Avalonia.Controls.Control? TryInvokeFactoryMethod(MethodInfo method, object? instance, Type propertyType)
    {
        try
        {
            var parameters = method.GetParameters();
            if (parameters.Length == 0)
                return method.Invoke(instance, null) as global::Avalonia.Controls.Control;
            if (parameters.Length == 1 && parameters[0].ParameterType == typeof(Type))
                return method.Invoke(instance, new object[] { propertyType }) as global::Avalonia.Controls.Control;
        }
        catch
        {
            return null;
        }
        return null;
    }

    #endregion
}

/// <summary>
/// A simple delegate command implementation for button bindings.
/// </summary>
internal class UrsaDelegateCommand : global::System.Windows.Input.ICommand
{
    private readonly Action _execute;
    private readonly Func<bool>? _canExecute;

    public event EventHandler? CanExecuteChanged;

    public UrsaDelegateCommand(Action execute, Func<bool>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;

    public void Execute(object? parameter) => _execute();

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
