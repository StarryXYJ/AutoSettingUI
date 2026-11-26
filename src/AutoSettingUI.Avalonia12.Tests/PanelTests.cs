using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AutoSettingUI.Avalonia.Attributes;
using AutoSettingUI.Avalonia.Controls;
using AutoSettingUI.Core.Attributes;
using AutoSettingUI.Core.Interfaces;
using AutoSettingUI.Core.Models;
using AutoSettingUI.DynamicLocalization;
using DynamicLocalization.Core;
using DynamicLocalization.Core.Providers;
using System.Globalization;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using NUnit.Framework;

[assembly: AvaloniaTestApplication(typeof(AutoSettingUI.Avalonia12.Tests.TestApp))]

namespace AutoSettingUI.Avalonia12.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<Application>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

[SettingUI]
public sealed class TestSettings
{
    [Title("Name")]
    public string Name { get; set; } = "Before";
    [Title("Samples"), NumericUpDown(Minimum = 1, Maximum = 128)]
    public int Samples { get; set; } = 16;
    [Title("Enabled"), CheckBox]
    public bool Enabled { get; set; } = true;
}

[SettingUI]
public sealed class CommandSettings
{
    public Action Synchronous { get; set; } = null!;
    public Func<Task> Asynchronous { get; set; } = null!;
}

[SettingUI]
public sealed class InputSettings
{
    [Validation(Required = true)]
    public string RequiredText { get; set; } = "initial";
    public int Number { get; set; } = 12;
}

[SettingUI]
public sealed class DynamicSettings : INotifyPropertyChanged
{
    [Hide] public bool Locked { get; private set; }
    [Hide] public bool ThrowOnCondition { get; set; }
    [AutoSettingUI.Core.Attributes.ReadOnly(nameof(IsLocked))]
    public string Name { get; set; } = "Dynamic";
    [CommandCanExecute(nameof(CanRun))]
    public Action Run { get; set; } = () => { };
    public bool IsLocked() => ThrowOnCondition ? throw new InvalidOperationException("condition failed") : Locked;
    public bool CanRun() => !Locked;
    public event PropertyChangedEventHandler? PropertyChanged;
    public void SetLocked(bool value) { Locked = value; PropertyChanged?.Invoke(this, new(nameof(Locked))); }
}

[SettingUI]
public sealed class NotifyingSettings : INotifyPropertyChanged
{
    private int _samples = 7;
    [NumericUpDown(Minimum = 1, Maximum = 128)]
    public int Samples { get => _samples; set { _samples = value; PropertyChanged?.Invoke(this, new(nameof(Samples))); } }
    public event PropertyChangedEventHandler? PropertyChanged;
}

public sealed class CountingAccessor : IPropertyValueAccessor
{
    private readonly ReflectionPropertyAccessor _inner = new();
    public int Writes { get; private set; }
    public object? GetValue(object target, string propertyName) => _inner.GetValue(target, propertyName);
    public void SetValue(object target, string propertyName, object? value) { Writes++; _inner.SetValue(target, propertyName, value); }
    public object? GetEnumValue(string typeName, string value) => _inner.GetEnumValue(typeName, value);
}

public enum TestMode { First, Second }

[SettingUI]
public sealed class EnumSettings
{
    public TestMode Mode { get; set; }
}

[SettingUI]
public sealed class ObservableControls : INotifyPropertyChanged
{
    private string _name = "Before";
    private bool _enabled = true;
    private TestMode _mode;
    public int Writes { get; private set; }
    public string Name { get => _name; set { _name = value; Writes++; PropertyChanged?.Invoke(this, new(nameof(Name))); } }
    public bool Enabled { get => _enabled; set { _enabled = value; Writes++; PropertyChanged?.Invoke(this, new(nameof(Enabled))); } }
    public TestMode Mode { get => _mode; set { _mode = value; Writes++; PropertyChanged?.Invoke(this, new(nameof(Mode))); } }
    public event PropertyChangedEventHandler? PropertyChanged;
    public void SetAll(string name, bool enabled, TestMode mode)
    {
        _name = name; _enabled = enabled; _mode = mode;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }
}

[SettingUI]
public sealed class CollectionSettings
{
    [CollectionEditor]
    public ObservableCollection<CollectionItem> Items { get; } = new();
}

public sealed class CollectionItem
{
    public string Name { get; set; } = "Item";
}

public sealed class LegacyEnumAccessor : IPropertyValueAccessor
{
    private readonly ReflectionPropertyAccessor _inner = new();
    public int EnumRequests { get; private set; }
    public object? GetValue(object target, string propertyName) => _inner.GetValue(target, propertyName);
    public void SetValue(object target, string propertyName, object? value) => _inner.SetValue(target, propertyName, value);
    public object? GetEnumValue(string typeName, string value)
    {
        EnumRequests++;
        return typeName == typeof(TestMode).FullName ? Enum.Parse<TestMode>(value) : null;
    }
}

[SettingUI]
[MainHeader("settings.header", UseResourceKey = true)]
public sealed class LocalizedSettings
{
    [Title("settings.name", UseResourceKey = true)]
    [Placeholder("settings.placeholder", UseResourceKey = true)]
    public string Name { get; set; } = "";
}

public sealed class TestLocalizationService : ILocalizationService
{
    private EventHandler? _changed;
    public int SubscriberCount { get; private set; }
    public Dictionary<string, string> Translations { get; } = new();
    public string? GetString(string key) => Translations.GetValueOrDefault(key);
    public event EventHandler? LocalizationChanged
    {
        add { _changed += value; SubscriberCount++; }
        remove { _changed -= value; SubscriberCount--; }
    }
    public void Notify() => _changed?.Invoke(this, EventArgs.Empty);
}

public sealed class TestDynamicProvider : ILocalizationProvider
{
    public string Name => "Test";
    public IEnumerable<CultureInfo> GetAvailableCultures() => new[] { new CultureInfo("fr-FR"), new CultureInfo("en-US") };
    public string? GetString(string key, CultureInfo culture) => key == "language" ? culture.Name : null;
    public bool TryGetString(string key, CultureInfo culture, out string? value)
    {
        value = GetString(key, culture);
        return value != null;
    }
    public Task ReloadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}

public class PanelTests
{
    [AvaloniaTest]
    public void DynamicStatesFollowCurrentTargetAfterReplacement()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Avalonia/")) { Source = new Uri("avares://AutoSettingUI.Avalonia/Themes/Generic.axaml") });
        var first = new DynamicSettings();
        var second = new DynamicSettings();
        var panel = new AvaloniaAutoSettingPanel { Targets = new[] { first }, ShowNavigation = false };
        var window = new Window { Content = panel, Width = 400, Height = 400 };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs();
            first.SetLocked(true);
            Assert.That(panel.GetVisualDescendants().OfType<TextBox>().Single().IsReadOnly, Is.True);
            Assert.That(panel.GetVisualDescendants().OfType<Button>().Single(b => b.Content?.ToString() == "Run").IsEnabled, Is.False);
            panel.Targets = new[] { second }; Dispatcher.UIThread.RunJobs();
            first.SetLocked(false);
            second.SetLocked(true);
            Assert.That(panel.GetVisualDescendants().OfType<TextBox>().Single().IsReadOnly, Is.True);
            Assert.That(panel.GetVisualDescendants().OfType<Button>().Single(b => b.Content?.ToString() == "Run").IsEnabled, Is.False);
            second.SetLocked(false);
            Assert.That(panel.GetVisualDescendants().OfType<TextBox>().Single().IsReadOnly, Is.False);
            Assert.That(panel.GetVisualDescendants().OfType<Button>().Single(b => b.Content?.ToString() == "Run").IsEnabled, Is.True);
            second.ThrowOnCondition = true;
            Assert.Throws<System.Reflection.TargetInvocationException>(() => panel.Refresh());
            second.ThrowOnCondition = false;
        }
        finally { panel.Targets = null; window.Close(); }
    }

    [AvaloniaTest]
    public void InvalidTextKeepsExistingWritebackRules()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Avalonia/")) { Source = new Uri("avares://AutoSettingUI.Avalonia/Themes/Generic.axaml") });
        var settings = new InputSettings();
        var panel = new AvaloniaAutoSettingPanel { Targets = new[] { settings }, ShowNavigation = false };
        var window = new Window { Content = panel, Width = 400, Height = 400 };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs();
            var text = panel.GetVisualDescendants().OfType<TextBox>().Single(x => x.Text == "initial");
            var number = panel.GetVisualDescendants().OfType<TextBox>().Single(x => x.Text == "12");
            text.Text = ""; number.Text = "invalid"; Dispatcher.UIThread.RunJobs();
            Assert.That(settings.RequiredText, Is.EqualTo("initial"));
            Assert.That(settings.Number, Is.EqualTo(12));
            text.Text = "updated"; number.Text = "34"; Dispatcher.UIThread.RunJobs();
            Assert.That(settings.RequiredText, Is.EqualTo("updated"));
            Assert.That(settings.Number, Is.EqualTo(34));
        }
        finally { panel.Targets = null; window.Close(); }
    }

    [AvaloniaTest]
    public void CommandButtonsInvokeSynchronousAndAsyncDelegates()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Avalonia/")) { Source = new Uri("avares://AutoSettingUI.Avalonia/Themes/Generic.axaml") });
        var calls = 0;
        var pending = new TaskCompletionSource();
        var settings = new CommandSettings { Synchronous = () => calls++, Asynchronous = () => { calls++; return pending.Task; } };
        var panel = new AvaloniaAutoSettingPanel { Targets = new[] { settings }, ShowNavigation = false };
        var window = new Window { Content = panel, Width = 400, Height = 400 };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs();
            var buttons = panel.GetVisualDescendants().OfType<Button>().ToArray();
            buttons.Single(b => b.Content?.ToString() == nameof(CommandSettings.Synchronous)).RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            var asyncButton = buttons.Single(b => b.Content?.ToString() == nameof(CommandSettings.Asynchronous));
            asyncButton.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            asyncButton.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.That(calls, Is.EqualTo(3));
            pending.SetException(new InvalidOperationException("failure"));
            Dispatcher.UIThread.RunJobs();
        }
        finally { panel.Targets = null; window.Close(); }
    }

    [AvaloniaTest]
    public void CommandButtonUsesCurrentDelegate()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Avalonia/")) { Source = new Uri("avares://AutoSettingUI.Avalonia/Themes/Generic.axaml") });
        var oldCalls = 0;
        var newCalls = 0;
        var settings = new CommandSettings { Synchronous = () => oldCalls++ };
        var panel = new AvaloniaAutoSettingPanel { Targets = new[] { settings }, ShowNavigation = false };
        var window = new Window { Content = panel, Width = 400, Height = 400 };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs();
            var button = panel.GetVisualDescendants().OfType<Button>().Single(b => b.Content?.ToString() == nameof(CommandSettings.Synchronous));
            settings.Synchronous = () => newCalls++;
            button.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.That(oldCalls, Is.Zero);
            Assert.That(newCalls, Is.EqualTo(1));
            settings.Synchronous = null!;
            button.RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.That(newCalls, Is.EqualTo(1));
        }
        finally { panel.Targets = null; window.Close(); }
    }

    [AvaloniaTest]
    public void BackgroundPropertyChangesAreAppliedOnUiThread()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Avalonia/")) { Source = new Uri("avares://AutoSettingUI.Avalonia/Themes/Generic.axaml") });
        var textSettings = new ObservableControls();
        var numericSettings = new NotifyingSettings();
        var panel = new AvaloniaAutoSettingPanel { Targets = new object[] { textSettings, numericSettings }, ShowNavigation = false };
        var window = new Window { Content = panel, Width = 500, Height = 700 };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs();
            var text = panel.GetVisualDescendants().OfType<TextBox>().Single(x => x.Text == "Before");
            var number = panel.GetVisualDescendants().OfType<NumericUpDown>().Single();
            Task.Run(() => { textSettings.Name = "Background"; numericSettings.Samples = 25; }).GetAwaiter().GetResult();
            Dispatcher.UIThread.RunJobs();
            Assert.That(text.Text, Is.EqualTo("Background"));
            Assert.That(number.Value, Is.EqualTo(25));
            Task.Run(() => { textSettings.Name = "Discarded"; numericSettings.Samples = 30; }).GetAwaiter().GetResult();
            panel.Targets = null;
            Dispatcher.UIThread.RunJobs();
            Assert.That(panel.GetVisualDescendants().OfType<NumericUpDown>(), Is.Empty);
        }
        finally { panel.Targets = null; window.Close(); }
    }

    [AvaloniaTest]
    public void RecycledCollectionEditorsWriteToTheirCurrentItems()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Avalonia/")) { Source = new Uri("avares://AutoSettingUI.Avalonia/Themes/Generic.axaml") });
        var target = new CollectionSettings();
        for (var i = 0; i < 50; i++) target.Items.Add(new CollectionItem { Name = $"Item {i}" });
        var panel = new AvaloniaAutoSettingPanel { Targets = new[] { target }, ShowNavigation = false };
        var window = new Window { Content = panel, Width = 600, Height = 400 };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs();
            var list = panel.GetVisualDescendants().OfType<ListBox>().Single();
            list.ScrollIntoView(target.Items[49]); Dispatcher.UIThread.RunJobs();
            Assert.That(panel.GetVisualDescendants().OfType<TextBox>().Any(x => x.Text == "Item 0"), Is.False);
            var lastText = panel.GetVisualDescendants().OfType<TextBox>().Single(x => x.Text == "Item 49");
            lastText.Text = "Changed last"; Dispatcher.UIThread.RunJobs();
            Assert.That(target.Items[49].Name, Is.EqualTo("Changed last"));
            Assert.That(target.Items[0].Name, Is.EqualTo("Item 0"));
            list.ScrollIntoView(target.Items[0]); Dispatcher.UIThread.RunJobs();
            Assert.That(panel.GetVisualDescendants().OfType<TextBox>().Any(x => x.Text == "Item 0"), Is.True);
        }
        finally { panel.Targets = null; window.Close(); }
    }

    [AvaloniaTest]
    public void RemovedCollectionItemIsReleasedWhilePanelRemainsOpen()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Avalonia/")) { Source = new Uri("avares://AutoSettingUI.Avalonia/Themes/Generic.axaml") });
        var target = new CollectionSettings();
        var panel = new AvaloniaAutoSettingPanel { Targets = new[] { target }, ShowNavigation = false };
        var window = new Window { Content = panel, Width = 600, Height = 700 };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs();
            var weak = AddAndRemoveItem(target, panel);
            for (var i = 0; i < 10 && weak.IsAlive; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); Dispatcher.UIThread.RunJobs(); }
            Assert.That(weak.IsAlive, Is.False);
            GC.KeepAlive(panel);
        }
        finally { panel.Targets = null; window.Close(); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference AddAndRemoveItem(CollectionSettings target, AvaloniaAutoSettingPanel panel)
    {
        var item = new CollectionItem();
        target.Items.Add(item);
        Dispatcher.UIThread.RunJobs();
        Assert.That(panel.GetVisualDescendants().OfType<TextBox>().Any(x => x.Text == "Item"), Is.True);
        var weak = new WeakReference(item);
        target.Items.Remove(item);
        Dispatcher.UIThread.RunJobs();
        return weak;
    }

    [AvaloniaTest]
    public void OrdinaryControlsFollowNamedAndAllPropertiesNotifications()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Avalonia/")) { Source = new Uri("avares://AutoSettingUI.Avalonia/Themes/Generic.axaml") });
        var target = new ObservableControls();
        var panel = new AvaloniaAutoSettingPanel { Targets = new[] { target }, ShowNavigation = false };
        var window = new Window { Content = panel, Width = 400, Height = 500 };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var text = panel.GetVisualDescendants().OfType<TextBox>().Single(x => x.Text == "Before");
            var toggle = panel.GetVisualDescendants().OfType<ToggleSwitch>().Single();
            var combo = panel.GetVisualDescendants().OfType<ComboBox>().Single();
            target.Name = "Named";
            target.Enabled = false;
            target.Mode = TestMode.Second;
            Dispatcher.UIThread.RunJobs();
            Assert.That(text.Text, Is.EqualTo("Named"));
            Assert.That(toggle.IsChecked, Is.False);
            Assert.That(combo.SelectedItem, Is.EqualTo(nameof(TestMode.Second)));
            Assert.That(target.Writes, Is.EqualTo(3));
            target.SetAll("All", true, TestMode.First);
            Dispatcher.UIThread.RunJobs();
            Assert.That(text.Text, Is.EqualTo("All"));
            Assert.That(toggle.IsChecked, Is.True);
            Assert.That(combo.SelectedItem, Is.EqualTo(nameof(TestMode.First)));
            Assert.That(target.Writes, Is.EqualTo(3));
            text.Text = "Edited";
            toggle.IsChecked = false;
            combo.SelectedItem = nameof(TestMode.Second);
            Dispatcher.UIThread.RunJobs();
            Assert.That(target.Name, Is.EqualTo("Edited"));
            Assert.That(target.Enabled, Is.False);
            Assert.That(target.Mode, Is.EqualTo(TestMode.Second));
            Assert.That(target.Writes, Is.EqualTo(6));
        }
        finally { panel.Targets = null; window.Close(); }
    }

    [AvaloniaTest]
    public void EnumBindingUsesLegacyCustomAccessor()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Avalonia/")) { Source = new Uri("avares://AutoSettingUI.Avalonia/Themes/Generic.axaml") });
        var target = new EnumSettings();
        var accessor = new LegacyEnumAccessor();
        var panel = new AvaloniaAutoSettingPanel { Targets = new[] { target }, PropertyAccessor = accessor, ShowNavigation = false };
        var window = new Window { Content = panel, Width = 400, Height = 400 };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            panel.GetVisualDescendants().OfType<ComboBox>().Single().SelectedItem = nameof(TestMode.Second);
            Assert.That(target.Mode, Is.EqualTo(TestMode.Second));
            Assert.That(accessor.EnumRequests, Is.EqualTo(1));
        }
        finally { panel.Targets = null; window.Close(); }
    }

    [AvaloniaTest]
    public void EmptyTargetsCanBePopulatedAfterTemplateIsApplied()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Avalonia/")) { Source = new Uri("avares://AutoSettingUI.Avalonia/Themes/Generic.axaml") });
        var targets = new ObservableCollection<object>();
        var panel = new AvaloniaAutoSettingPanel { Targets = targets, ShowNavigation = false };
        var window = new Window { Content = panel, Width = 400, Height = 400 };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            targets.Add(new NotifyingSettings());
            Dispatcher.UIThread.RunJobs();
            Assert.That(panel.GetVisualDescendants().OfType<NumericUpDown>().Single().Value, Is.EqualTo(7));
            targets.Clear();
            Dispatcher.UIThread.RunJobs();
            Assert.That(panel.GetVisualDescendants().OfType<NumericUpDown>(), Is.Empty);
            targets.Add(new NotifyingSettings { Samples = 19 });
            Dispatcher.UIThread.RunJobs();
            Assert.That(panel.GetVisualDescendants().OfType<NumericUpDown>().Single().Value, Is.EqualTo(19));
        }
        finally { panel.Targets = null; window.Close(); }
    }

    [AvaloniaTest]
    public void ReplacingAndClearingTargetsRebuildsTheForm()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Avalonia/")) { Source = new Uri("avares://AutoSettingUI.Avalonia/Themes/Generic.axaml") });
        var first = new NotifyingSettings();
        var accessor = new CountingAccessor();
        var targets = new ObservableCollection<object> { first };
        var panel = new AvaloniaAutoSettingPanel { PropertyAccessor = accessor, Targets = targets, ShowNavigation = false };
        var window = new Window { Content = panel, Width = 400, Height = 400 };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var oldControl = panel.GetVisualDescendants().OfType<NumericUpDown>().Single();
            var second = new NotifyingSettings { Samples = 11 };
            targets[0] = second;
            Dispatcher.UIThread.RunJobs();
            var current = panel.GetVisualDescendants().OfType<NumericUpDown>().Single();
            Assert.That(current.Value, Is.EqualTo(11));
            current.Value = 12;
            Assert.That(second.Samples, Is.EqualTo(12));
            Assert.That(accessor.Writes, Is.GreaterThan(0));
            oldControl.Value = 30;
            Assert.That(first.Samples, Is.EqualTo(7));
            second.Samples = 21;
            Assert.That(current.Value, Is.EqualTo(21));
            targets.Clear();
            Dispatcher.UIThread.RunJobs();
            current.Value = 40;
            Assert.That(second.Samples, Is.EqualTo(21));
            Assert.That(panel.GetVisualDescendants().OfType<NumericUpDown>(), Is.Empty);
        }
        finally { window.Close(); }
    }

    [AvaloniaTest]
    public void CustomLocalizationUpdatesAndUnsubscribes()
    {
        var styles = Application.Current!.Styles;
        styles.Add(new FluentTheme());
        styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Avalonia/"))
        {
            Source = new Uri("avares://AutoSettingUI.Avalonia/Themes/Generic.axaml")
        });
        var first = new TestLocalizationService();
        first.Translations["settings.header"] = "First header";
        first.Translations["settings.name"] = "First name";
        first.Translations["settings.placeholder"] = "First hint";
        var panel = new AvaloniaAutoSettingPanel
        {
            Targets = new object[] { new LocalizedSettings() },
            LocalizationService = first
        };
        var window = new Window { Width = 400, Height = 400, Content = panel };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var textBox = panel.GetVisualDescendants().OfType<TextBox>().Single();
            var tree = panel.GetVisualDescendants().OfType<TreeView>().Single();
            var node = ((IEnumerable<NavigationNode>)tree.ItemsSource!).Single();
            Assert.That(node.Title, Is.EqualTo("First header"));
            Assert.That(textBox.PlaceholderText, Is.EqualTo("First hint"));
            Assert.That(panel.GetVisualDescendants().OfType<TextBlock>().Any(x => x.Text == "First name"), Is.True);

            first.Translations["settings.header"] = "Second header";
            first.Translations["settings.name"] = "Second name";
            first.Translations["settings.placeholder"] = "Second hint";
            Task.Run(first.Notify).GetAwaiter().GetResult();
            Dispatcher.UIThread.RunJobs();
            Assert.That(node.Title, Is.EqualTo("Second header"));
            Assert.That(textBox.PlaceholderText, Is.EqualTo("Second hint"));
            Assert.That(panel.GetVisualDescendants().OfType<TextBlock>().Any(x => x.Text == "Second name"), Is.True);

            var second = new TestLocalizationService();
            panel.LocalizationService = second;
            Assert.That(first.SubscriberCount, Is.Zero);
            Assert.That(second.SubscriberCount, Is.EqualTo(1));
            Assert.That(node.Title, Is.EqualTo("settings.header"));
            Assert.That(textBox.PlaceholderText, Is.EqualTo("settings.placeholder"));
            window.Content = null;
            Assert.That(second.SubscriberCount, Is.Zero);
            second.Translations["settings.header"] = "Reattached header";
            window.Content = panel;
            Dispatcher.UIThread.RunJobs();
            Assert.That(second.SubscriberCount, Is.EqualTo(1));
            Assert.That(node.Title, Is.EqualTo("Reattached header"));
            panel.LocalizationService = null;
            Assert.That(second.SubscriberCount, Is.Zero);
        }
        finally { window.Close(); }
    }

    [Test]
    public void DynamicLocalizationAdapterForwardsChangesAndCanDetach()
    {
        var service = new CultureService();
        var originalCulture = service.CurrentCulture;
        service.RegisterProvider(new TestDynamicProvider());
        var adapter = new DynamicLocalizationAdapter(service);
        var changes = 0;
        adapter.LocalizationChanged += (_, _) => changes++;
        try
        {
            Assert.That(adapter.GetString("missing"), Is.EqualTo(service.GetString("missing")));
            service.SetCulture("fr-FR");
            Assert.That(changes, Is.GreaterThan(0));
            Assert.That(adapter.GetString("language"), Is.EqualTo("fr-FR"));
            adapter.Dispose();
            var afterDispose = changes;
            service.SetCulture("en-US");
            Assert.That(changes, Is.EqualTo(afterDispose));
        }
        finally
        {
            adapter.Dispose();
            service.CurrentCulture = originalCulture;
        }
    }

    [AvaloniaTest]
    public void CompiledTemplateAndBindingsWorkWithAvalonia12()
    {
        var styles = Application.Current!.Styles;
        styles.Add(new FluentTheme());
        styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Avalonia/"))
        {
            Source = new Uri("avares://AutoSettingUI.Avalonia/Themes/Generic.axaml")
        });
        var settings = new TestSettings();
        var panel = new AvaloniaAutoSettingPanel { Targets = new object[] { settings }, ShowNavigation = false };
        var window = new Window { Width = 400, Height = 400, Content = panel };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var controls = panel.GetVisualDescendants().ToArray();
            var text = controls.OfType<TextBox>().Single(x => x.Text == "Before");
            var number = controls.OfType<NumericUpDown>().Single();
            var toggle = controls.OfType<CheckBox>().Single();
            text.Text = "After";
            number.Value = 32;
            toggle.IsChecked = false;
            Dispatcher.UIThread.RunJobs();
            Assert.Multiple(() =>
            {
                Assert.That(settings.Name, Is.EqualTo("After"));
                Assert.That(settings.Samples, Is.EqualTo(32));
                Assert.That(settings.Enabled, Is.False);
            });
        }
        finally { window.Close(); }
    }
}
