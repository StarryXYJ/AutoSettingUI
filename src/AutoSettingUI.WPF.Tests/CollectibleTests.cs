using System.Collections.ObjectModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using AutoSettingUI.WPF.Controls;
using NUnit.Framework;
namespace AutoSettingUI.WPF.Tests;
public class CollectibleTests
{
    [Test, Apartment(ApartmentState.STA)]
    public void ClearingRealPanelReleasesTarget()
    {
        var (weak, panel) = OpenAndClose();
        for (var i = 0; i < 10 && weak.IsAlive; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); Pump(); }
        Assert.That(weak.IsAlive, Is.False);
        GC.KeepAlive(panel);
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference, WpfAutoSettingPanel) OpenAndClose()
    {
        var context = new AssemblyLoadContext("wpf fixture", isCollectible: true);
        var assembly = context.LoadFromAssemblyPath(Path.Combine(TestContext.CurrentContext.TestDirectory, "fixture", "WpfCollectibleFixture.dll"));
        var target = Activator.CreateInstance(assembly.GetType("WpfCollectibleSettings")!)!;
        var panel = new WpfAutoSettingPanel { Targets = new ObservableCollection<object> { target } };
        var window = new Window { Content = panel, Width = 500, Height = 500, ShowInTaskbar = false };
        window.Show(); Pump();
        var controls = Descendants(panel).ToArray();
        controls.OfType<TextBox>().Single(x => x.Text == "Before").Text = "After";
        controls.OfType<ComboBox>().Single().SelectedItem = "Second";
        controls.OfType<ToggleButton>().Single(x => x.Content?.ToString() == "Enabled").IsChecked = false;
        Pump();
        Assert.That(target.GetType().GetProperty("Name")!.GetValue(target), Is.EqualTo("After"));
        Assert.That(target.GetType().GetProperty("Mode")!.GetValue(target)!.ToString(), Is.EqualTo("Second"));
        Assert.That(target.GetType().GetProperty("Enabled")!.GetValue(target), Is.False);
        panel.Targets = null; window.Content = null; window.Close(); Pump();
        var weak = new WeakReference(target); context.Unload(); return (weak, panel);
    }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i); yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }
    private static void Pump() { var frame = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => frame.Continue = false); Dispatcher.PushFrame(frame); }
}
