using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Avalonia;
using AutoSettingUI.Avalonia.Controls;
using AutoSettingUI.Core.Providers;
using NUnit.Framework;

namespace AutoSettingUI.Avalonia12.Tests;

public class CollectibleTests
{
    [Test]
    public void ReflectionProviderDistinguishesTypesWithTheSameFullName()
    {
        var first = new AssemblyLoadContext("first", isCollectible: true);
        var second = new AssemblyLoadContext("second", isCollectible: true);
        try
        {
            var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "fixture", "CollectibleFixture.dll");
            var firstType = first.LoadFromAssemblyPath(path).GetType("CollectibleSettings")!;
            var secondType = second.LoadFromAssemblyPath(path).GetType("CollectibleSettings")!;
            var provider = new ReflectionSettingDescriptorProvider();
            provider.RegisterType(firstType);
            provider.RegisterType(secondType);
            var firstMode = provider.GetDescriptor(firstType)!.Properties.Single(p => p.PropertyName == "Mode");
            var secondMode = provider.GetDescriptor(secondType)!.Properties.Single(p => p.PropertyName == "Mode");
            Assert.That(provider.GetAllDescriptors(), Has.Count.EqualTo(2));
            Assert.That(provider.GetDescriptor(firstType.FullName!), Is.SameAs(provider.GetDescriptor(secondType)));
            Assert.That(firstMode.PropertyType, Is.SameAs(firstType.GetProperty("Mode")!.PropertyType));
            Assert.That(secondMode.PropertyType, Is.SameAs(secondType.GetProperty("Mode")!.PropertyType));
        }
        finally { first.Unload(); second.Unload(); }
    }

    [AvaloniaTest]
    public void NumericPanelReleasesCollectibleContext()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Avalonia/")) { Source = new Uri("avares://AutoSettingUI.Avalonia/Themes/Generic.axaml") });
        var (weak, panel) = OpenAndClose();
        for (var i = 0; weak.IsAlive && i < 10; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); Dispatcher.UIThread.RunJobs(); }
        Assert.That(weak.IsAlive, Is.False, "The collectible context must be released after the panel is cleared.");
        GC.KeepAlive(panel);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference, AvaloniaAutoSettingPanel) OpenAndClose()
    {
        var context = new AssemblyLoadContext("settings", isCollectible: true);
        var assembly = context.LoadFromAssemblyPath(Path.Combine(TestContext.CurrentContext.TestDirectory, "fixture", "CollectibleFixture.dll"));
        var target = Activator.CreateInstance(assembly.GetType("CollectibleSettings")!)!;
        var panel = new AvaloniaAutoSettingPanel { Targets = new[] { target }, ShowNavigation = false };
        var window = new Window { Content = panel, Width = 600, Height = 1000 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var numbers = panel.GetVisualDescendants().OfType<NumericUpDown>().ToArray();
        var number = numbers.Single(x => x.Value == 16);
        var scale = numbers.Single(x => x.Value == 1.5m);
        var toggle = panel.GetVisualDescendants().OfType<CheckBox>().Single();
        var custom = panel.GetVisualDescendants().OfType<Slider>().Single();
        var plain = panel.GetVisualDescendants().OfType<ToggleSwitch>().Single();
        var mode = panel.GetVisualDescendants().OfType<ComboBox>().Single();
        var text = panel.GetVisualDescendants().OfType<TextBox>().Single(x => x.Text == "Before");
        var itemText = panel.GetVisualDescendants().OfType<TextBox>().Single(x => x.Text == "Item before");
        Assert.That(number.Value, Is.EqualTo(16));
        number.Value = 32;
        Dispatcher.UIThread.RunJobs();
        Assert.That(target.GetType().GetProperty("Samples")!.GetValue(target), Is.EqualTo(32));
        scale.Value = 2.5m;
        toggle.IsChecked = false;
        custom.Value = 6;
        plain.IsChecked = false;
        text.Text = "After";
        itemText.Text = "Item after";
        mode.SelectedItem = "Second";
        Dispatcher.UIThread.RunJobs();
        Assert.That(target.GetType().GetProperty("Scale")!.GetValue(target), Is.EqualTo(2.5d));
        Assert.That(target.GetType().GetProperty("Enabled")!.GetValue(target), Is.False);
        Assert.That(target.GetType().GetProperty("Custom")!.GetValue(target), Is.EqualTo(6d));
        Assert.That(target.GetType().GetProperty("PlainToggle")!.GetValue(target), Is.False);
        Assert.That(target.GetType().GetProperty("Name")!.GetValue(target), Is.EqualTo("After"));
        Assert.That(target.GetType().GetProperty("Mode")!.GetValue(target)!.ToString(), Is.EqualTo("Second"));
        var item = ((System.Collections.IList)target.GetType().GetProperty("Items")!.GetValue(target)!)[0]!;
        Assert.That(item.GetType().GetProperty("Name")!.GetValue(item), Is.EqualTo("Item after"));
        target.GetType().GetProperty("Samples")!.SetValue(target, 48);
        target.GetType().GetProperty("Scale")!.SetValue(target, 3.5d);
        target.GetType().GetProperty("Enabled")!.SetValue(target, true);
        Dispatcher.UIThread.RunJobs();
        Assert.That(number.Value, Is.EqualTo(48));
        Assert.That(scale.Value, Is.EqualTo(3.5m));
        Assert.That(toggle.IsChecked, Is.True);
        var pluginsType = typeof(global::Avalonia.AvaloniaObject).Assembly.GetType("Avalonia.Data.Core.Plugins.BindingPlugins")!;
        var plugins = (System.Collections.IEnumerable)pluginsType.GetProperty("PropertyAccessors", BindingFlags.Static | BindingFlags.Public)!.GetValue(null)!;
        var plugin = plugins.Cast<object>().Single(x => x.GetType().Name == "ReflectionMethodAccessorPlugin");
        var cache = (System.Collections.IDictionary)plugin.GetType().GetField("_methodLookup", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(plugin)!;
        Assert.That(cache.Keys.Cast<object>().Any(key => Equals(key.GetType().GetField("Item1")!.GetValue(key), target.GetType())), Is.False, "Avalonia must not cache the collectible DTO type");
        var inpc = plugins.Cast<object>().Single(x => x.GetType().Name == "InpcPropertyAccessorPlugin");
        var properties = (System.Collections.IDictionary)inpc.GetType().GetField("_propertyLookup", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(inpc)!;
        Assert.That(properties.Keys.Cast<object>().Any(key => Equals(key.GetType().GetField("Item1")!.GetValue(key), target.GetType())), Is.False, "Avalonia must not cache DTO properties");
        panel.Targets = null;
        window.Content = null;
        window.Close();
        Dispatcher.UIThread.RunJobs();
        Assert.That(target.GetType().GetProperty("SubscriberCount")!.GetValue(target), Is.EqualTo(0));
        var weak = new WeakReference(context);
        context.Unload();
        return (weak, panel);
    }
}
