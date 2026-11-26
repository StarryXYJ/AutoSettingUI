using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using AutoSettingUI.Avalonia.Controls;
using AutoSettingUI.Core.Attributes;
using AutoSettingUI.Core.Interfaces;
using AutoSettingUI.Core.Models;
using AutoSettingUI.Core.Providers;
using AutoSettingUI.Core.Registry;
using AutoSettingUI.Ursa.Controls;
using NUnit.Framework;

[assembly: AvaloniaTestApplication(typeof(AutoSettingUI.Avalonia11.Tests.TestApp))]

namespace AutoSettingUI.Avalonia11.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<Application>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

[SettingUI]
[MainHeader("header", UseResourceKey = true)]
public sealed class Settings
{
    [Title("label", UseResourceKey = true)]
    public string Name { get; set; } = "";
}

[SettingUI]
public sealed class CommandSettings { public Action? Run { get; set; } }

public enum SampleMode { First, Second }

[SettingUI]
public sealed class EnumSettings
{
    public SampleMode Mode { get; set; }
}

[SettingUI]
public sealed class ObservableSettings : INotifyPropertyChanged
{
    private string _name = "Before";
    private bool _enabled = true;
    public string Name { get => _name; set { _name = value; PropertyChanged?.Invoke(this, new(nameof(Name))); } }
    public bool Enabled { get => _enabled; set { _enabled = value; PropertyChanged?.Invoke(this, new(nameof(Enabled))); } }
    public event PropertyChangedEventHandler? PropertyChanged;
    public void SetAll(string name, bool enabled) { _name = name; _enabled = enabled; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null)); }
}

[SettingUI]
public sealed class UrsaLifetimeSettings : INotifyPropertyChanged
{
    private PropertyChangedEventHandler? _changed;
    public string Name { get; set; } = "Before";
    [Hide]
    public int SubscriberCount => _changed?.GetInvocationList().Length ?? 0;
    public event PropertyChangedEventHandler? PropertyChanged { add => _changed += value; remove => _changed -= value; }
}

[SettingUI]
public sealed class CollectionSettings
{
    [CollectionEditor]
    public ObservableCollection<CollectionEntry> Items { get; } = new();
}

public sealed class CollectionEntry { public string Name { get; set; } = "Item"; }

public sealed class Localizer : ILocalizationService
{
    private EventHandler? _changed;
    public int Subscribers { get; private set; }
    public string Language { get; set; } = "one";
    public string? GetString(string key) => $"{Language}-{key}";
    public event EventHandler? LocalizationChanged
    {
        add { _changed += value; Subscribers++; }
        remove { _changed -= value; Subscribers--; }
    }
    public void Notify() => _changed?.Invoke(this, EventArgs.Empty);
}

public class LocalizationTests
{
    [AvaloniaTest]
    public void CommandButtonsUseCurrentDelegates()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        foreach (var assembly in new[] { "AutoSettingUI.Avalonia", "AutoSettingUI.Ursa" })
            Application.Current.Styles.Add(new StyleInclude(new Uri($"avares://{assembly}/")) { Source = new Uri($"avares://{assembly}/Themes/Generic.axaml") });
        var calls = 0;
        var first = new CommandSettings { Run = () => calls += 100 };
        var second = new CommandSettings { Run = () => calls += 100 };
        var avalonia = new AvaloniaAutoSettingPanel { Targets = new[] { first }, ShowNavigation = false };
        var ursa = new UrsaAutoSettingPanel { Targets = new[] { second }, ShowNavigation = false };
        var window = new Window { Width = 600, Height = 700, Content = new StackPanel { Children = { avalonia, ursa } } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs();
            first.Run = () => calls++; second.Run = () => calls++;
            foreach (var panel in new Control[] { avalonia, ursa })
                panel.GetVisualDescendants().OfType<Button>().Single(b => b.Content?.ToString() == "Run")
                    .RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.That(calls, Is.EqualTo(2));
        }
        finally { avalonia.Targets = null; ursa.Targets = null; window.Close(); }
    }

    [AvaloniaTest]
    public void BackgroundPropertyChangesUpdateAvaloniaAndUrsaOnUiThread()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        foreach (var assembly in new[] { "AutoSettingUI.Avalonia", "AutoSettingUI.Ursa" })
            Application.Current.Styles.Add(new StyleInclude(new Uri($"avares://{assembly}/")) { Source = new Uri($"avares://{assembly}/Themes/Generic.axaml") });
        var first = new ObservableSettings();
        var second = new ObservableSettings();
        var avalonia = new AvaloniaAutoSettingPanel { Targets = new[] { first }, ShowNavigation = false };
        var ursa = new UrsaAutoSettingPanel { Targets = new[] { second }, ShowNavigation = false };
        var window = new Window { Width = 600, Height = 700, Content = new StackPanel { Children = { avalonia, ursa } } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs();
            Task.Run(() => { first.Name = "First"; second.Name = "Second"; }).GetAwaiter().GetResult();
            Dispatcher.UIThread.RunJobs();
            Assert.That(avalonia.GetVisualDescendants().OfType<TextBox>().Single().Text, Is.EqualTo("First"));
            Assert.That(ursa.GetVisualDescendants().OfType<TextBox>().Single().Text, Is.EqualTo("Second"));
        }
        finally { avalonia.Targets = null; ursa.Targets = null; window.Close(); }
    }

    [AvaloniaTest]
    public void RemovedCollectionItemsAreReleasedByAvaloniaAndUrsa()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        foreach (var assembly in new[] { "AutoSettingUI.Avalonia", "AutoSettingUI.Ursa" })
            Application.Current.Styles.Add(new StyleInclude(new Uri($"avares://{assembly}/")) { Source = new Uri($"avares://{assembly}/Themes/Generic.axaml") });
        var first = new CollectionSettings();
        var second = new CollectionSettings();
        var avalonia = new AvaloniaAutoSettingPanel { Targets = new[] { first }, ShowNavigation = false };
        var ursa = new UrsaAutoSettingPanel { Targets = new[] { second }, ShowNavigation = false };
        var window = new Window { Width = 700, Height = 900, Content = new StackPanel { Children = { avalonia, ursa } } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs();
            var firstWeak = AddAndRemoveItem(first, avalonia);
            var secondWeak = AddAndRemoveItem(second, ursa);
            for (var i = 0; i < 10 && (firstWeak.IsAlive || secondWeak.IsAlive); i++) { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); Dispatcher.UIThread.RunJobs(); }
            Assert.That(firstWeak.IsAlive, Is.False);
            Assert.That(secondWeak.IsAlive, Is.False);
            GC.KeepAlive(avalonia); GC.KeepAlive(ursa);
        }
        finally { avalonia.Targets = null; ursa.Targets = null; window.Close(); }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference AddAndRemoveItem(CollectionSettings settings, Control panel)
    {
        var item = new CollectionEntry();
        settings.Items.Add(item); Dispatcher.UIThread.RunJobs();
        Assert.That(panel.GetVisualDescendants().OfType<TextBox>().Any(x => x.Text == "Item"), Is.True);
        var weak = new WeakReference(item);
        settings.Items.Remove(item); Dispatcher.UIThread.RunJobs();
        return weak;
    }

    [AvaloniaTest]
    public void UrsaRendersRegisteredAndReflectionTargetsTogether()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Ursa/")) { Source = new Uri("avares://AutoSettingUI.Ursa/Themes/Generic.axaml") });
        var provider = new ReflectionSettingDescriptorProvider();
        provider.RegisterType(typeof(Settings));
        AotSettingRegistry.RegisterProvider(provider, new ReflectionPropertyAccessor());
        var first = new Settings { Name = "Registered" };
        var second = new UrsaLifetimeSettings { Name = "Fallback" };
        var panel = new UrsaAutoSettingPanel { Targets = new object[] { first, second }, ShowNavigation = false };
        var window = new Window { Width = 400, Height = 700, Content = panel };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs();
            var texts = panel.GetVisualDescendants().OfType<TextBox>().ToArray();
            texts.Single(x => x.Text == "Registered").Text = "First";
            texts.Single(x => x.Text == "Fallback").Text = "Second";
            Dispatcher.UIThread.RunJobs();
            Assert.That(first.Name, Is.EqualTo("First"));
            Assert.That(second.Name, Is.EqualTo("Second"));
        }
        finally { panel.Targets = null; window.Close(); AotSettingRegistry.Clear(); }
    }

    [AvaloniaTest]
    public void UrsaClearsAndRebuildsTargets()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Ursa/")) { Source = new Uri("avares://AutoSettingUI.Ursa/Themes/Generic.axaml") });
        var first = new UrsaLifetimeSettings();
        var targets = new ObservableCollection<object> { first };
        var panel = new UrsaAutoSettingPanel { Targets = targets, ShowNavigation = false };
        var window = new Window { Width = 400, Height = 400, Content = panel };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var oldText = panel.GetVisualDescendants().OfType<TextBox>().Single();
            Assert.That(first.SubscriberCount, Is.EqualTo(1));
            targets.Clear();
            Dispatcher.UIThread.RunJobs();
            Assert.That(first.SubscriberCount, Is.Zero);
            Assert.That(panel.GetVisualDescendants().OfType<TextBox>(), Is.Empty);
            oldText.Text = "Stale";
            Dispatcher.UIThread.RunJobs();
            Assert.That(first.Name, Is.EqualTo("Before"));
            var next = new UrsaLifetimeSettings { Name = "Next" };
            targets.Add(next);
            Dispatcher.UIThread.RunJobs();
            Assert.That(panel.GetVisualDescendants().OfType<TextBox>().Single().Text, Is.EqualTo("Next"));
            panel.Targets = null;
            Dispatcher.UIThread.RunJobs();
            Assert.That(next.SubscriberCount, Is.Zero);
            Assert.That(panel.GetVisualDescendants().OfType<TextBox>(), Is.Empty);
        }
        finally { panel.Targets = null; window.Close(); }
    }

    [AvaloniaTest]
    public void AvaloniaOrdinaryControlsFollowAllPropertiesNotification()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Avalonia/")) { Source = new Uri("avares://AutoSettingUI.Avalonia/Themes/Generic.axaml") });
        var target = new ObservableSettings();
        var panel = new AvaloniaAutoSettingPanel { Targets = new[] { target }, ShowNavigation = false };
        var window = new Window { Width = 400, Height = 400, Content = panel };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var text = panel.GetVisualDescendants().OfType<TextBox>().Single();
            var toggle = panel.GetVisualDescendants().OfType<ToggleSwitch>().Single();
            target.SetAll("After", false);
            Dispatcher.UIThread.RunJobs();
            Assert.That(text.Text, Is.EqualTo("After"));
            Assert.That(toggle.IsChecked, Is.False);
        }
        finally { panel.Targets = null; window.Close(); }
    }

    [AvaloniaTest]
    public void UrsaOrdinaryControlsFollowAllPropertiesNotification()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Ursa/")) { Source = new Uri("avares://AutoSettingUI.Ursa/Themes/Generic.axaml") });
        var target = new ObservableSettings();
        var panel = new UrsaAutoSettingPanel { Targets = new[] { target }, ShowNavigation = false };
        var window = new Window { Width = 400, Height = 400, Content = panel };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var text = panel.GetVisualDescendants().OfType<TextBox>().Single();
            var toggle = panel.GetVisualDescendants().OfType<ToggleSwitch>().Single();
            target.SetAll("After", false);
            Dispatcher.UIThread.RunJobs();
            Assert.That(text.Text, Is.EqualTo("After"));
            Assert.That(toggle.IsChecked, Is.False);
        }
        finally { panel.Targets = null; window.Close(); }
    }

    [AvaloniaTest]
    public void AvaloniaAndUrsaEnumsWriteBack()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        foreach (var assembly in new[] { "AutoSettingUI.Avalonia", "AutoSettingUI.Ursa" })
            Application.Current.Styles.Add(new StyleInclude(new Uri($"avares://{assembly}/")) { Source = new Uri($"avares://{assembly}/Themes/Generic.axaml") });
        var first = new EnumSettings();
        var second = new EnumSettings();
        var avalonia = new AvaloniaAutoSettingPanel { Targets = new[] { first }, ShowNavigation = false };
        var ursa = new UrsaAutoSettingPanel { Targets = new[] { second }, ShowNavigation = false };
        var window = new Window { Width = 800, Height = 500, Content = new StackPanel { Children = { avalonia, ursa } } };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            avalonia.GetVisualDescendants().OfType<ComboBox>().Single().SelectedItem = nameof(SampleMode.Second);
            ursa.GetVisualDescendants().OfType<ComboBox>().Single().SelectedItem = nameof(SampleMode.Second);
            Assert.That(first.Mode, Is.EqualTo(SampleMode.Second));
            Assert.That(second.Mode, Is.EqualTo(SampleMode.Second));
        }
        finally { avalonia.Targets = null; ursa.Targets = null; window.Close(); }
    }

    [AvaloniaTest]
    public void EmptyAvaloniaTargetsCanBePopulatedAfterTemplateIsApplied()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Avalonia/"))
        {
            Source = new Uri("avares://AutoSettingUI.Avalonia/Themes/Generic.axaml")
        });
        var targets = new ObservableCollection<object>();
        var panel = new AvaloniaAutoSettingPanel { Targets = targets, ShowNavigation = false };
        var window = new Window { Width = 400, Height = 400, Content = panel };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            targets.Add(new Settings { Name = "First" });
            Dispatcher.UIThread.RunJobs();
            Assert.That(panel.GetVisualDescendants().OfType<TextBox>().Single().Text, Is.EqualTo("First"));
            targets.Clear();
            Dispatcher.UIThread.RunJobs();
            Assert.That(panel.GetVisualDescendants().OfType<TextBox>(), Is.Empty);
            targets.Add(new Settings { Name = "Second" });
            Dispatcher.UIThread.RunJobs();
            Assert.That(panel.GetVisualDescendants().OfType<TextBox>().Single().Text, Is.EqualTo("Second"));
        }
        finally { panel.Targets = null; window.Close(); }
    }

    [AvaloniaTest]
    public void AvaloniaAndUrsaPanelsUpdateAndDetach()
    {
        var styles = Application.Current!.Styles;
        styles.Add(new FluentTheme());
        foreach (var assembly in new[] { "AutoSettingUI.Avalonia", "AutoSettingUI.Ursa" })
            styles.Add(new StyleInclude(new Uri($"avares://{assembly}/"))
            {
                Source = new Uri($"avares://{assembly}/Themes/Generic.axaml")
            });

        var service = new Localizer();
        var avalonia = new AvaloniaAutoSettingPanel { Targets = new object[] { new Settings() }, LocalizationService = service };
        var ursa = new UrsaAutoSettingPanel { Targets = new object[] { new Settings() }, LocalizationService = service };
        var host = new StackPanel { Children = { avalonia, ursa } };
        var window = new Window { Width = 800, Height = 800, Content = host };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            Assert.That(service.Subscribers, Is.EqualTo(2));
            CheckPanel(avalonia, "one-header", "one-label");
            CheckPanel(ursa, "one-header", "one-label");
            service.Language = "two";
            Task.Run(service.Notify).GetAwaiter().GetResult();
            Dispatcher.UIThread.RunJobs();
            CheckPanel(avalonia, "two-header", "two-label");
            CheckPanel(ursa, "two-header", "two-label");
            window.Content = null;
            Assert.That(service.Subscribers, Is.Zero);
            service.Language = "three";
            window.Content = host;
            Dispatcher.UIThread.RunJobs();
            Assert.That(service.Subscribers, Is.EqualTo(2));
            CheckPanel(avalonia, "three-header", "three-label");
            CheckPanel(ursa, "three-header", "three-label");
        }
        finally { window.Close(); }
    }

    private static void CheckPanel(TemplatedControl panel, string header, string label)
    {
        var descendants = panel.GetVisualDescendants().ToArray();
        var tree = descendants.OfType<TreeView>().Single();
        var node = ((IEnumerable<NavigationNode>)tree.ItemsSource!).Single();
        Assert.That(node.Title, Is.EqualTo(header));
        Assert.That(descendants.OfType<TextBlock>().Any(x => x.Text == label), Is.True);
    }
}
