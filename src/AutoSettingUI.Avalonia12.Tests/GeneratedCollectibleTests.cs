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
    public void UnrelatedGeneratedProviderDoesNotHideReflectionSettings()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Avalonia/")) { Source = new Uri("avares://AutoSettingUI.Avalonia/Themes/Generic.axaml") });
        var generated = CreatePanel();
        var settings = new TestSettings();
        var panel = new AvaloniaAutoSettingPanel { Targets = new[] { settings }, ShowNavigation = false };
        var window = new Window { Content = panel, Width = 400, Height = 400 };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs();
            var text = panel.GetVisualDescendants().OfType<TextBox>().Single(x => x.Text == "Before");
            text.Text = "After"; Dispatcher.UIThread.RunJobs();
            Assert.That(settings.Name, Is.EqualTo("After"));
            var weak = Close(generated);
            Collect(weak);
            Assert.That(weak.IsAlive, Is.False, "An unrelated open panel must not retain the generated provider.");
        }
        finally
        {
            panel.Targets = null; window.Close();
            if (generated.Context is not null) Close(generated);
            AotSettingRegistry.Clear();
        }
    }

    [AvaloniaTest]
    public void MixedGeneratedAndReflectionTargetsUseTheirOwnAccessors()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Avalonia/")) { Source = new Uri("avares://AutoSettingUI.Avalonia/Themes/Generic.axaml") });
        var generated = CreatePanel();
        var settings = new TestSettings { Samples = 19 };
        var panel = new AvaloniaAutoSettingPanel { Targets = new[] { generated.Target!, settings }, ShowNavigation = false };
        var window = new Window { Content = panel, Width = 500, Height = 900 };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs();
            var numbers = panel.GetVisualDescendants().OfType<NumericUpDown>().ToArray();
            numbers.Single(x => x.Value == 16).Value = 31;
            numbers.Single(x => x.Value == 19).Value = 29;
            Assert.That(generated.Target!.GetType().GetProperty("Samples")!.GetValue(generated.Target), Is.EqualTo(31));
            Assert.That(settings.Samples, Is.EqualTo(29));
        }
        finally
        {
            panel.Targets = null; window.Close();
            if (generated.Context is not null) Close(generated);
            AotSettingRegistry.Clear();
        }
    }

    [AvaloniaTest]
    public void GeneratedProviderUnregistersOnlyItsUnloadingContext()
    {
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.Styles.Add(new StyleInclude(new Uri("avares://AutoSettingUI.Avalonia/")) { Source = new Uri("avares://AutoSettingUI.Avalonia/Themes/Generic.axaml") });
        Assert.That(ProviderCount(), Is.Zero);
        var first = CreatePanel();
        var second = CreatePanel();
        try
        {
            Assert.That(ProviderCount(), Is.EqualTo(2));
            AssertProviderIdentity(first, second);
            var firstWeak = Close(first);
            Collect(firstWeak);
            Assert.That(firstWeak.IsAlive, Is.False, "The first generated provider must be unregistered on unload.");
            Assert.That(ProviderCount(), Is.EqualTo(1));
            EditSecondPanel(second);
            var secondWeak = Close(second);
            Collect(secondWeak);
            Assert.That(secondWeak.IsAlive, Is.False);
            Assert.That(ProviderCount(), Is.Zero);
        }
        finally
        {
            if (first.Context is not null) Close(first);
            if (second.Context is not null) Close(second);
            AotSettingRegistry.Clear();
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int ProviderCount() => AotSettingRegistry.GetAllProviders().Count;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void AssertProviderIdentity(PanelScope first, PanelScope second)
    {
        var firstType = first.Target!.GetType();
        var secondType = second.Target!.GetType();
        var providers = AotSettingRegistry.GetAllProviders();
        var firstProvider = providers.Single(p => p.GetType().Assembly == firstType.Assembly);
        var secondProvider = providers.Single(p => p.GetType().Assembly == secondType.Assembly);
        Assert.That(firstProvider.HasDescriptor(firstType), Is.True);
        Assert.That(firstProvider.HasDescriptor(secondType), Is.False);
        Assert.That(secondProvider.HasDescriptor(firstType), Is.False);
        Assert.That(secondProvider.HasDescriptor(secondType), Is.True);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void EditSecondPanel(PanelScope scope)
    {
        var control = scope.Panel!.GetVisualDescendants().OfType<NumericUpDown>().Single();
        control.Value = 27;
        Assert.That(scope.Target!.GetType().GetProperty("Samples")!.GetValue(scope.Target), Is.EqualTo(27));
        scope.Panel!.GetVisualDescendants().OfType<ComboBox>().Single().SelectedItem = "Second";
        Assert.That(scope.Target.GetType().GetProperty("Mode")!.GetValue(scope.Target)!.ToString(), Is.EqualTo("Second"));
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
