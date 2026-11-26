using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AutoSettingUI.Avalonia.Controls;
using AutoSettingUI.Core.Registry;
using NUnit.Framework;

namespace AutoSettingUI.Avalonia12.Tests;

public class GeneratedCollectibleTests
{
    [AvaloniaTest]
    public void GeneratedProviderUnregistersOnlyItsUnloadingContext()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Avalonia/")) { Source = new Uri("avares://AutoSettingUI.Avalonia/Themes/Generic.axaml") });
        Assert.That(AotSettingRegistry.GetAllProviders(), Is.Empty);
        var first = CreatePanel();
        var second = CreatePanel();
        try
        {
            Assert.That(AotSettingRegistry.GetAllProviders(), Has.Count.EqualTo(2));
            var firstWeak = Close(first);
            Collect(firstWeak);
            Assert.That(firstWeak.IsAlive, Is.False, "The first generated provider must be unregistered on unload.");
            Assert.That(AotSettingRegistry.GetAllProviders(), Has.Count.EqualTo(1));
            EditSecondPanel(second);
            var secondWeak = Close(second);
            Collect(secondWeak);
            Assert.That(secondWeak.IsAlive, Is.False);
            Assert.That(AotSettingRegistry.GetAllProviders(), Is.Empty);
        }
        finally
        {
            if (first.Context is not null) Close(first);
            if (second.Context is not null) Close(second);
            AotSettingRegistry.Clear();
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void EditSecondPanel(PanelScope scope)
    {
        var control = scope.Panel!.GetVisualDescendants().OfType<NumericUpDown>().Single();
        control.Value = 27;
        Assert.That(scope.Target!.GetType().GetProperty("Samples")!.GetValue(scope.Target), Is.EqualTo(27));
    }

    private sealed class PanelScope
    {
        public AssemblyLoadContext? Context;
        public object? Target;
        public AvaloniaAutoSettingPanel? Panel;
        public Window? Window;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static PanelScope CreatePanel()
    {
        var context = new AssemblyLoadContext("generated settings", isCollectible: true);
        var assembly = context.LoadFromAssemblyPath(Path.Combine(TestContext.CurrentContext.TestDirectory, "fixture", "GeneratedCollectibleFixture.dll"));
        var target = Activator.CreateInstance(assembly.GetType("GeneratedCollectibleSettings")!)!;
        var panel = new AvaloniaAutoSettingPanel { Targets = new[] { target }, ShowNavigation = false };
        var window = new Window { Content = panel, Width = 400, Height = 400 };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.That(panel.GetVisualDescendants().OfType<NumericUpDown>().Single().Value, Is.EqualTo(16));
        return new PanelScope { Context = context, Target = target, Panel = panel, Window = window };
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference Close(PanelScope scope)
    {
        scope.Panel!.Targets = null;
        scope.Window!.Content = null;
        scope.Window.Close();
        scope.Window = null;
        scope.Panel = null;
        scope.Target = null;
        Dispatcher.UIThread.RunJobs();
        var context = scope.Context!;
        scope.Context = null;
        var weak = new WeakReference(context);
        context.Unload();
        return weak;
    }

    private static void Collect(WeakReference weak)
    {
        for (var i = 0; weak.IsAlive && i < 10; i++)
        {
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); Dispatcher.UIThread.RunJobs();
        }
    }
}
