using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AutoSettingUI.Ursa.Controls;
using AutoSettingUI.Avalonia.Controls;
using NUnit.Framework;
namespace AutoSettingUI.Avalonia11.Tests;
public class UrsaCollectibleTests
{
    [AvaloniaTest]
    public void ClearingAvalonia11PanelReleasesCollectibleContext()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Avalonia/")) { Source = new Uri("avares://AutoSettingUI.Avalonia/Themes/Generic.axaml") });
        var (weak, panel) = OpenAndCloseAvalonia();
        for (var i = 0; i < 10 && weak.IsAlive; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); Dispatcher.UIThread.RunJobs(); }
        Assert.That(weak.IsAlive, Is.False);
        GC.KeepAlive(panel);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference, AvaloniaAutoSettingPanel) OpenAndCloseAvalonia()
    {
        var context = new AssemblyLoadContext("avalonia fixture", isCollectible: true);
        var assembly = context.LoadFromAssemblyPath(Path.Combine(TestContext.CurrentContext.TestDirectory, "fixture", "UrsaCollectibleFixture.dll"));
        var target = Activator.CreateInstance(assembly.GetType("AvaloniaCollectibleSettings")!)!;
        var panel = new AvaloniaAutoSettingPanel { Targets = new[] { target }, ShowNavigation = false };
        var window = new Window { Content = panel, Width = 600, Height = 900 };
        window.Show(); Dispatcher.UIThread.RunJobs();
        var number = panel.GetVisualDescendants().OfType<NumericUpDown>().Single();
        Assert.That(number.Value, Is.EqualTo(16));
        number.Value = 32;
        Assert.That(target.GetType().GetProperty("Samples")!.GetValue(target), Is.EqualTo(32));
        target.GetType().GetProperty("Samples")!.SetValue(target, 48);
        Assert.That(number.Value, Is.EqualTo(48));
        var itemText = panel.GetVisualDescendants().OfType<TextBox>().Single(x => x.Text == "Item before");
        itemText.Text = "Item after"; Dispatcher.UIThread.RunJobs();
        var item = ((System.Collections.IList)target.GetType().GetProperty("Items")!.GetValue(target)!)[0]!;
        Assert.That(item.GetType().GetProperty("Name")!.GetValue(item), Is.EqualTo("Item after"));
        panel.Targets = null; window.Content = null; window.Close(); Dispatcher.UIThread.RunJobs();
        var weak = new WeakReference(context); context.Unload(); return (weak, panel);
    }

    [AvaloniaTest]
    public void ClearingRealPanelReleasesCollectibleContext()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Ursa/")) { Source = new Uri("avares://AutoSettingUI.Ursa/Themes/Generic.axaml") });
        var (weak, panel) = OpenAndClose();
        for (var i = 0; i < 10 && weak.IsAlive; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); Dispatcher.UIThread.RunJobs(); }
        Assert.That(weak.IsAlive, Is.False);
        GC.KeepAlive(panel);
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference, UrsaAutoSettingPanel) OpenAndClose()
    {
        var context = new AssemblyLoadContext("ursa fixture", isCollectible: true);
        var assembly = context.LoadFromAssemblyPath(Path.Combine(TestContext.CurrentContext.TestDirectory, "fixture", "UrsaCollectibleFixture.dll"));
        var target = Activator.CreateInstance(assembly.GetType("UrsaCollectibleSettings")!)!;
        var panel = new UrsaAutoSettingPanel { Targets = new[] { target }, ShowNavigation = false };
        var window = new Window { Content = panel, Width = 600, Height = 900 };
        window.Show(); Dispatcher.UIThread.RunJobs();
        var text = panel.GetVisualDescendants().OfType<TextBox>().Single(x => x.Text == "Before");
        text.Text = "After"; Dispatcher.UIThread.RunJobs();
        Assert.That(target.GetType().GetProperty("Name")!.GetValue(target), Is.EqualTo("After"));
        var number = panel.GetVisualDescendants().OfType<global::Ursa.Controls.NumericIntUpDown>().Single();
        Assert.That(number.Value, Is.EqualTo(16));
        number.Value = 32;
        Assert.That(target.GetType().GetProperty("Samples")!.GetValue(target), Is.EqualTo(32));
        target.GetType().GetProperty("Samples")!.SetValue(target, 48);
        Assert.That(number.Value, Is.EqualTo(48));
        var itemText = panel.GetVisualDescendants().OfType<TextBox>().Single(x => x.Text == "Item before");
        itemText.Text = "Item after";
        Dispatcher.UIThread.RunJobs();
        var item = ((System.Collections.IList)target.GetType().GetProperty("Items")!.GetValue(target)!)[0]!;
        Assert.That(item.GetType().GetProperty("Name")!.GetValue(item), Is.EqualTo("Item after"));
        panel.Targets = null; window.Content = null; window.Close(); Dispatcher.UIThread.RunJobs();
        var weak = new WeakReference(context); context.Unload(); return (weak, panel);
    }
}
