using System.Collections.ObjectModel;
using System.Threading;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using AutoSettingUI.Core.Attributes;
using AutoSettingUI.Core.Interfaces;
using AutoSettingUI.Core.Models;
using AutoSettingUI.Core.Providers;
using AutoSettingUI.Core.Registry;
using AutoSettingUI.WPF.Controls;
using NUnit.Framework;

namespace AutoSettingUI.WPF.Tests;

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
public sealed class LifetimeSettings : INotifyPropertyChanged
{
    private PropertyChangedEventHandler? _changed;
    public string Name { get; set; } = "Before";
    [Hide]
    public int SubscriberCount => _changed?.GetInvocationList().Length ?? 0;
    public event PropertyChangedEventHandler? PropertyChanged { add => _changed += value; remove => _changed -= value; }
}

[SettingUI]
public sealed class ObservableSettings : INotifyPropertyChanged
{
    private string _name = "Before";
    private bool _enabled = true;
    private SampleMode _mode;
    [Hide]
    public int Writes { get; private set; }
    public string Name { get => _name; set { _name = value; Writes++; PropertyChanged?.Invoke(this, new(nameof(Name))); } }
    public bool Enabled { get => _enabled; set { _enabled = value; Writes++; PropertyChanged?.Invoke(this, new(nameof(Enabled))); } }
    public SampleMode Mode { get => _mode; set { _mode = value; Writes++; PropertyChanged?.Invoke(this, new(nameof(Mode))); } }
    public event PropertyChangedEventHandler? PropertyChanged;
    public void SetAll(string name, bool enabled, SampleMode mode) { _name = name; _enabled = enabled; _mode = mode; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null)); }
}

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
    [Test, Apartment(ApartmentState.STA)]
    public void CommandButtonUsesCurrentDelegate()
    {
        var calls = 0;
        var target = new CommandSettings { Run = () => calls += 100 };
        var panel = new WpfAutoSettingPanel { Targets = new ObservableCollection<object> { target } };
        var window = new Window { Width = 400, Height = 500, Content = panel, ShowInTaskbar = false };
        try
        {
            window.Show(); PumpDispatcher();
            var button = Descendants(panel).OfType<Button>().Single(b => b.Content?.ToString() == "Run");
            target.Run = () => calls++;
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.That(calls, Is.EqualTo(1));
            target.Run = null;
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.That(calls, Is.EqualTo(1));
        }
        finally { panel.Targets = null; window.Close(); }
    }

    [Test, Apartment(ApartmentState.STA)]
    public void BackgroundPropertyChangesAreAppliedOnUiThread()
    {
        var target = new ObservableSettings();
        var panel = new WpfAutoSettingPanel { Targets = new ObservableCollection<object> { target } };
        var window = new Window { Width = 400, Height = 500, Content = panel, ShowInTaskbar = false };
        try
        {
            window.Show(); PumpDispatcher();
            var text = Descendants(panel).OfType<TextBox>().Single();
            Task.Run(() => target.Name = "Background").GetAwaiter().GetResult();
            PumpDispatcher();
            Assert.That(text.Text, Is.EqualTo("Background"));
            Task.Run(() => target.Name = "Discarded").GetAwaiter().GetResult();
            panel.Targets = null;
            PumpDispatcher();
            Assert.That(Descendants(panel).OfType<TextBox>(), Is.Empty);
        }
        finally { panel.Targets = null; window.Close(); }
    }

    [Test, Apartment(ApartmentState.STA)]
    public void RegisteredAndReflectionTargetsCanSharePanel()
    {
        var provider = new ReflectionSettingDescriptorProvider();
        provider.RegisterType(typeof(Settings));
        AotSettingRegistry.RegisterProvider(provider, new ReflectionPropertyAccessor());
        var first = new Settings { Name = "Registered" };
        var second = new LifetimeSettings { Name = "Fallback" };
        var panel = new WpfAutoSettingPanel { Targets = new ObservableCollection<object> { first, second } };
        var window = new Window { Width = 400, Height = 700, Content = panel, ShowInTaskbar = false };
        try
        {
            window.Show(); PumpDispatcher();
            var texts = Descendants(panel).OfType<TextBox>().ToArray();
            texts.Single(x => x.Text == "Registered").Text = "First";
            texts.Single(x => x.Text == "Fallback").Text = "Second";
            Assert.That(first.Name, Is.EqualTo("First"));
            Assert.That(second.Name, Is.EqualTo("Second"));
        }
        finally { panel.Targets = null; window.Close(); AotSettingRegistry.Clear(); }
    }

    [Test, Apartment(ApartmentState.STA)]
    public void OrdinaryControlsFollowNamedAndAllPropertiesNotifications()
    {
        var target = new ObservableSettings();
        var panel = new WpfAutoSettingPanel { Targets = new ObservableCollection<object> { target } };
        var window = new Window { Width = 400, Height = 500, Content = panel, ShowInTaskbar = false };
        try
        {
            window.Show(); PumpDispatcher();
            var controls = Descendants(panel).ToArray();
            var text = controls.OfType<TextBox>().Single();
            var toggle = controls.OfType<System.Windows.Controls.Primitives.ToggleButton>().Single(x => x.Content?.ToString() == "Enabled");
            var combo = controls.OfType<ComboBox>().Single();
            target.Name = "Named"; target.Enabled = false; target.Mode = SampleMode.Second; PumpDispatcher();
            Assert.That(text.Text, Is.EqualTo("Named"));
            Assert.That(toggle.IsChecked, Is.False);
            Assert.That(combo.SelectedItem, Is.EqualTo(nameof(SampleMode.Second)));
            Assert.That(target.Writes, Is.EqualTo(3));
            target.SetAll("All", true, SampleMode.First); PumpDispatcher();
            Assert.That(text.Text, Is.EqualTo("All"));
            Assert.That(toggle.IsChecked, Is.True);
            Assert.That(combo.SelectedItem, Is.EqualTo(nameof(SampleMode.First)));
            Assert.That(target.Writes, Is.EqualTo(3));
            text.Text = "Edited"; toggle.IsChecked = false; combo.SelectedItem = nameof(SampleMode.Second); PumpDispatcher();
            Assert.That(target.Name, Is.EqualTo("Edited"));
            Assert.That(target.Enabled, Is.False);
            Assert.That(target.Mode, Is.EqualTo(SampleMode.Second));
            Assert.That(target.Writes, Is.EqualTo(6));
        }
        finally { panel.Targets = null; window.Close(); }
    }

    [Test, Apartment(ApartmentState.STA)]
    public void ClearingTargetsRemovesFormAndSubscriptions()
    {
        var target = new LifetimeSettings();
        var targets = new ObservableCollection<object> { target };
        var panel = new WpfAutoSettingPanel { Targets = targets };
        var window = new Window { Width = 400, Height = 400, Content = panel, ShowInTaskbar = false };
        try
        {
            window.Show(); PumpDispatcher();
            var oldText = Descendants(panel).OfType<TextBox>().Single();
            Assert.That(target.SubscriberCount, Is.EqualTo(1));
            targets.Clear(); PumpDispatcher();
            Assert.That(target.SubscriberCount, Is.Zero);
            Assert.That(Descendants(panel).OfType<TextBox>(), Is.Empty);
            oldText.Text = "Stale"; PumpDispatcher();
            Assert.That(target.Name, Is.EqualTo("Before"));
            var next = new LifetimeSettings { Name = "Next" };
            targets.Add(next); PumpDispatcher();
            Assert.That(Descendants(panel).OfType<TextBox>().Single().Text, Is.EqualTo("Next"));
            panel.Targets = null; PumpDispatcher();
            Assert.That(next.SubscriberCount, Is.Zero);
            Assert.That(Descendants(panel).OfType<TextBox>(), Is.Empty);
        }
        finally { panel.Targets = null; window.Close(); }
    }

    [Test, Apartment(ApartmentState.STA)]
    public void EnumSelectionWritesBack()
    {
        var target = new EnumSettings();
        var panel = new WpfAutoSettingPanel { Targets = new ObservableCollection<object> { target } };
        var window = new Window { Width = 400, Height = 400, Content = panel, ShowInTaskbar = false };
        try
        {
            window.Show();
            PumpDispatcher();
            Descendants(panel).OfType<ComboBox>().Single().SelectedItem = nameof(SampleMode.Second);
            Assert.That(target.Mode, Is.EqualTo(SampleMode.Second));
        }
        finally { window.Close(); }
    }

    [Test, Apartment(ApartmentState.STA)]
    public void PanelUpdatesOnUiThreadAndDetaches()
    {
        var service = new Localizer();
        var panel = new WpfAutoSettingPanel
        {
            Targets = new ObservableCollection<object> { new Settings() },
            LocalizationService = service
        };
        var window = new Window { Width = 400, Height = 400, Content = panel, ShowInTaskbar = false };
        try
        {
            window.Show();
            PumpDispatcher();
            Assert.That(service.Subscribers, Is.EqualTo(1));
            CheckPanel(panel, "one-header", "one-label");
            service.Language = "two";
            Task.Run(service.Notify).GetAwaiter().GetResult();
            PumpDispatcher();
            CheckPanel(panel, "two-header", "two-label");
            window.Content = null;
            PumpDispatcher();
            Assert.That(service.Subscribers, Is.Zero);
            service.Language = "three";
            window.Content = panel;
            PumpDispatcher();
            Assert.That(service.Subscribers, Is.EqualTo(1));
            CheckPanel(panel, "three-header", "three-label");
        }
        finally { window.Close(); }
    }

    private static void CheckPanel(WpfAutoSettingPanel panel, string header, string label)
    {
        var nodes = Descendants(panel).ToArray();
        var tree = nodes.OfType<TreeView>().Single();
        var node = ((IEnumerable<NavigationNode>)tree.ItemsSource).Single();
        Assert.That(node.Title, Is.EqualTo(header));
        Assert.That(nodes.OfType<TextBlock>().Any(x => x.Text == label), Is.True);
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }

    private static void PumpDispatcher()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => frame.Continue = false);
        Dispatcher.PushFrame(frame);
    }
}
