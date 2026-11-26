using System;
using System.Collections.Generic;
using System.Linq;
using AutoSettingUI.Core.Attributes;
using AutoSettingUI.Core.Interfaces;
using AutoSettingUI.Core.Models;
using AutoSettingUI.Core.Registry;
using AutoSettingUI.Generator.Incremental;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace AutoSettingUI.Generator.Tests;

public sealed class GeneratedSettingProviderTests
{
    [Fact]
    public void SameNamedSettingsInDifferentNamespacesCompile()
    {
        const string source = @"
using AutoSettingUI.Core.Attributes;
namespace First { [SettingUI] public class Settings { public int Value { get; set; } } }
namespace Second { [SettingUI] public class Settings { public string Value { get; set; } } }
";
        RunGenerator(source, verifyCompilation: true);
    }

    [Fact]
    public void GeneratesNullMainHeaderWhenMissing()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    public int Value { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContainsInOrder(
            generated,
            "SettingClassDescriptor(",
            "\"TestNamespace.TestSettings\"",
            "\"TestSettings\"",
            "null");
    }

    [Fact]
    public void GeneratesMainHeaderFromAttribute()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
[MainHeader(""General Settings"")]
public class TestSettings
{
    public int Value { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "\"TestNamespace.TestSettings\"");
        AssertContains(generated, "\"TestSettings\"");
        AssertContains(generated, "General Settings");
    }

    [Fact]
    public void GeneratesPropertyWithCustomTitle()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    [Title(""Custom Name"")]
    public int Value { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "Custom Name");
        AssertContains(generated, "\"Value\"");
    }

    [Fact]
    public void GeneratesPropertyWithRange()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    [Range(0, 100)]
    public int Percentage { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "true,");
        AssertContains(generated, "0,");
        AssertContains(generated, "100,");
    }

    [Fact]
    public void GeneratesPropertyWithDescription()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    [Description(""This is a description"")]
    public int Value { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "This is a description");
    }

    [Fact]
    public void GeneratesPropertyWithPlaceholder()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    [Placeholder(""Enter value..."")]
    public string Name { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "Enter value...");
    }

    [Fact]
    public void GeneratesPasswordProperty()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    [Password]
    public string SecretKey { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "true,");
        AssertContains(generated, "'•'");
    }

    [Fact]
    public void GeneratesPasswordPropertyWithCustomMaskChar()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    [Password('*')]
    public string SecretKey { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "'*'");
    }

    [Fact]
    public void GeneratesReadOnlyProperty()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    [ReadOnly(true)]
    public int ReadOnlyValue { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "new PropertyDescriptor(");
        AssertContains(generated, "\"ReadOnlyValue\"");
    }

    [Fact]
    public void GeneratesReadOnlyPropertyWithMethodName()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    [ReadOnly(""CheckIfReadOnly"")]
    public int DynamicReadOnlyValue { get; set; }

    public bool CheckIfReadOnly() => false;
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "CheckIfReadOnly");
    }

    [Fact]
    public void HidesPropertyWithHideAttribute()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    public int VisibleValue { get; set; }

    [Hide]
    public int HiddenValue { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "\"VisibleValue\"");
        AssertDoesNotContain(generated, "pd_TestSettings_HiddenValue");
    }

    [Fact]
    public void GeneratesEnumPropertyWithValues()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

public enum TestEnum
{
    Option1,
    Option2,
    Option3
}

[SettingUI]
public class TestSettings
{
    public TestEnum SelectedOption { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "Option1");
        AssertContains(generated, "Option2");
        AssertContains(generated, "Option3");
    }

    [Fact]
    public void GeneratesItemsSourceProperty()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;
using System.Collections.Generic;

namespace TestNamespace;

public static class ItemProvider
{
    public static List<string> GetItems() => new();
}

[SettingUI]
public class TestSettings
{
    [ItemsSource(typeof(ItemProvider), ""GetItems"")]
    public string SelectedItem { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "TestNamespace.ItemProvider");
        AssertContains(generated, "GetItems");
    }

    [Fact]
    public void GeneratesControlBindingProperty()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

public class CustomControl { }

[SettingUI]
public class TestSettings
{
    [ControlBinding(typeof(CustomControl), ""ValueProperty"", ""Create"")]
    public int CustomBoundValue { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "TestNamespace.CustomControl");
        AssertContains(generated, "ValueProperty");
        AssertContains(generated, "Create");
    }

    [Fact]
    public void GeneratesSubHeader()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    public int FirstValue { get; set; }

    [SubHeader(""Advanced Options"")]
    public int AdvancedValue { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "SubSectionInfo");
        AssertContains(generated, "Advanced Options");
    }

    [Fact]
    public void GeneratesCollectionProperty()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;
using System.Collections.Generic;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    public List<string> Items { get; set; } = new();
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "\"Items\"");
    }

    [Fact]
    public void GeneratesCollectionEditorProperty()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;
using System.Collections.Generic;

namespace TestNamespace;

public class CustomEditor { }

[SettingUI]
public class TestSettings
{
    [CollectionEditor(typeof(CustomEditor), AllowAdd = false, AllowRemove = false)]
    public List<string> Items { get; set; } = new();
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "TestNamespace.CustomEditor");
        AssertContains(generated, "false,");
    }

    [Fact]
    public void GeneratesDelegateProperty()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    public System.Action SaveCommand { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "\"SaveCommand\"");
    }

    [Fact]
    public void GeneratesDelegatePropertyWithCanExecute()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    [CommandCanExecute(""CanSave"")]
    public System.Action SaveCommand { get; set; }

    public bool CanSave() => true;
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "CanSave");
    }

    [Fact]
    public void GeneratesMultipleClasses()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class FirstSettings
{
    public int Value1 { get; set; }
}

[SettingUI]
public class SecondSettings
{
    public string Value2 { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "\"TestNamespace.FirstSettings\"");
        AssertContains(generated, "\"TestNamespace.SecondSettings\"");
        AssertContains(generated, "Register_0()");
        AssertContains(generated, "Register_1()");
    }

    [Fact]
    public void GeneratesGetValueMethod()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    public int IntValue { get; set; }
    public string StringValue { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "public object? GetValue(object target, string propertyName)");
        AssertContains(generated, "case \"IntValue\": return t_0.IntValue;");
        AssertContains(generated, "case \"StringValue\": return t_0.StringValue;");
    }

    [Fact]
    public void GeneratesSetValueMethod()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    public int IntValue { get; set; }
    public string StringValue { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "public void SetValue(object target, string propertyName, object? value)");
        AssertContains(generated, "case \"IntValue\": s_0.IntValue = (int)value!; return;");
        AssertContains(generated, "case \"StringValue\": s_0.StringValue = (string)value!; return;");
    }

    [Fact]
    public void GeneratesGetEnumValueMethod()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

public enum Status
{
    Active,
    Inactive
}

[SettingUI]
public class TestSettings
{
    public Status CurrentStatus { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "public object? GetEnumValue(string typeName, string value)");
        AssertContains(generated, "TestNamespace.Status");
        AssertContains(generated, "Enum.Parse");
    }

    [Fact]
    public void GeneratesSettingUIWithControlFactory()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

public class MyFactory { }

[SettingUI(ControlFactory = typeof(MyFactory), FactoryMethod = ""CreateControl"")]
public class TestSettings
{
    public int Value { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "TestNamespace.MyFactory");
        AssertContains(generated, "CreateControl");
    }

    [Fact]
    public void GeneratesModuleInitializer()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    public int Value { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "[ModuleInitializer]");
        AssertContains(generated, "public static void Initialize()");
        AssertContains(generated, "AotSettingRegistry.RegisterProvider(instance);");
    }

    [Fact]
    public void GeneratesCorrectNamespace()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    public int Value { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "namespace AutoSettingUI.Generated");
    }

    [Fact]
    public void GeneratesCorrectInterfaces()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    public int Value { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "public sealed class GeneratedSettingProvider : ISettingDescriptorProvider, IPropertyValueAccessor");
    }

    [Fact]
    public void GeneratesGetDescriptorMethods()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    public int Value { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "public SettingClassDescriptor? GetDescriptor(Type type)");
        AssertContains(generated, "public SettingClassDescriptor? GetDescriptor(string typeName)");
    }

    [Fact]
    public void GeneratesGetAllDescriptorsMethod()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    public int Value { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "public IReadOnlyList<SettingClassDescriptor> GetAllDescriptors()");
    }

    [Fact]
    public void GeneratesHasDescriptorMethods()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    public int Value { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "public bool HasDescriptor(Type type)");
        AssertContains(generated, "public bool HasDescriptor(string typeName)");
    }

    [Fact]
    public void GeneratesForNestedNamespace()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace.Nested.Deep;

[SettingUI]
public class TestSettings
{
    public int Value { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "\"TestNamespace.Nested.Deep.TestSettings\"");
    }

    [Fact]
    public void GeneratesForGenericPropertyTypes()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;
using System.Collections.Generic;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    public Dictionary<string, int> Lookup { get; set; } = new();
    public List<int> Numbers { get; set; } = new();
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "\"Lookup\"");
        AssertContains(generated, "\"Numbers\"");
    }

    [Fact]
    public void GeneratesForNullablePropertyTypes()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    public int? NullableInt { get; set; }
    public string? NullableString { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "\"NullableInt\"");
        AssertContains(generated, "\"NullableString\"");
    }

    [Fact]
    public void SkipsPropertyWithoutPublicSetter()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    public int ReadOnlyProperty { get; }
    public int ReadWriteProperty { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "\"ReadOnlyProperty\"");
        AssertContains(generated, "\"ReadWriteProperty\"");
        
        Assert.DoesNotContain("case \"ReadOnlyProperty\": s_0.ReadOnlyProperty", generated);
        AssertContains(generated, "case \"ReadWriteProperty\": s_0.ReadWriteProperty");
    }

    [Fact]
    public void GeneratesForClassWithNoProperties()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class EmptySettings
{
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "\"TestNamespace.EmptySettings\"");
        AssertContains(generated, "Register_0()");
    }

    [Fact]
    public void GeneratesCorrectPropertyTypeNames()
    {
        var source = @"
using AutoSettingUI.Core.Attributes;

namespace TestNamespace;

[SettingUI]
public class TestSettings
{
    public int IntValue { get; set; }
    public string StringValue { get; set; }
    public double DoubleValue { get; set; }
    public bool BoolValue { get; set; }
}
";

        var generated = RunGenerator(source);

        AssertContains(generated, "\"IntValue\"");
        AssertContains(generated, "\"StringValue\"");
        AssertContains(generated, "\"DoubleValue\"");
        AssertContains(generated, "\"BoolValue\"");
    }

    private static string RunGenerator(string source, bool verifyCompilation = false)
    {
        var syntaxTree = CSharpSyntaxTree.ParseText(source);

        var systemRuntimeAssembly = AppDomain.CurrentDomain.GetAssemblies()
            .First(a => a.GetName().Name == "System.Runtime");

        var references = new[]
        {
            MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(Enumerable).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(SettingUIAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(TitleAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(MainHeaderAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(RangeAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(DescriptionAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(PlaceholderAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(PasswordAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ReadOnlyAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(HideAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ItemsSourceAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(ControlBindingAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(SubHeaderAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(CollectionEditorAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(CommandCanExecuteAttribute).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(System.Runtime.GCSettings).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(System.Collections.Generic.List<>).Assembly.Location),
            MetadataReference.CreateFromFile(typeof(System.Action).Assembly.Location),
            MetadataReference.CreateFromFile(systemRuntimeAssembly.Location)
        };

        var compilation = CSharpCompilation.Create(
            assemblyName: "GeneratorTests",
            syntaxTrees: new[] { syntaxTree },
            references: references,
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var generator = new AutoSettingGenerator();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(generator);
        driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out _);
        if (verifyCompilation)
        {
            var errors = outputCompilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
            Assert.True(errors.Length == 0, string.Join(Environment.NewLine, errors.Select(e => e.ToString())));
        }

        var runResult = driver.GetRunResult();
        var generated = runResult.Results
            .SelectMany(r => r.GeneratedSources)
            .Single(s => s.HintName == "GeneratedSettingProvider.g.cs")
            .SourceText
            .ToString();

        return generated;
    }

    private static void AssertContainsInOrder(string text, params string[] parts)
    {
        var index = 0;
        foreach (var part in parts)
        {
            var next = text.IndexOf(part, index, StringComparison.Ordinal);
            Assert.True(next >= 0, $"Expected to find '{part}' after index {index}.");
            index = next + part.Length;
        }
    }

    private static void AssertContains(string text, string expected)
    {
        Assert.True(text.Contains(expected, StringComparison.Ordinal), 
            $"Expected to find '{expected}' in generated code.");
    }

    private static void AssertDoesNotContain(string text, string notExpected)
    {
        Assert.False(text.Contains(notExpected, StringComparison.Ordinal), 
            $"Expected NOT to find '{notExpected}' in generated code.");
    }
}

public sealed class AotSettingRegistryTests
{
    [Fact]
    public void RegistrySnapshotsRemainSafeDuringConcurrentRegistration()
    {
        AotSettingRegistry.Clear();
        try
        {
            var first = new MockSettingDescriptorProvider("First");
            var second = new MockSettingDescriptorProvider("Second");
            AotSettingRegistry.RegisterProvider(first);
            var snapshot = AotSettingRegistry.GetAllProviders();
            AotSettingRegistry.RegisterProvider(second);
            Assert.Single(snapshot);
            Assert.Same(first, snapshot[0]);
            var provider = AotSettingRegistry.Provider!;
            var accessor = AotSettingRegistry.Accessor!;
            System.Threading.Tasks.Parallel.For(0, 1000, i =>
            {
                var temporary = new MockSettingDescriptorProvider("Temporary" + i);
                AotSettingRegistry.RegisterProvider(temporary);
                _ = provider.GetAllDescriptors();
                _ = provider.HasDescriptor("First");
                _ = accessor.GetEnumValue("Missing", "Value");
                _ = AotSettingRegistry.GetAllProviders().Count;
                AotSettingRegistry.UnregisterProvider(temporary);
            });
            Assert.Equal(2, AotSettingRegistry.GetAllProviders().Count);
        }
        finally { AotSettingRegistry.Clear(); }
    }

    [Fact]
    public void CompositeAccessorRoutesByTargetAndPreservesNullValues()
    {
        AotSettingRegistry.Clear();
        try
        {
            var firstProvider = new MockSettingDescriptorProvider(typeof(FirstRouteTarget).FullName!);
            var secondProvider = new MockSettingDescriptorProvider(typeof(SecondRouteTarget).FullName!);
            var firstAccessor = new StrictAccessor(typeof(FirstRouteTarget), null);
            var secondAccessor = new StrictAccessor(typeof(SecondRouteTarget), "second");
            AotSettingRegistry.RegisterProvider(firstProvider, firstAccessor);
            AotSettingRegistry.RegisterProvider(secondProvider, secondAccessor);
            var first = new FirstRouteTarget();
            var second = new SecondRouteTarget();
            var composite = AotSettingRegistry.Accessor!;
            Assert.Null(composite.GetValue(first, "Value"));
            Assert.Equal("second", composite.GetValue(second, "Value"));
            composite.SetValue(first, "Value", "updated");
            Assert.Equal(1, firstAccessor.Writes);
            Assert.Equal(0, secondAccessor.Writes);
        }
        finally { AotSettingRegistry.Clear(); }
    }

    [Fact]
    public void CompositeAccessorUsesFirstMatchingProviderAndFallsBackAfterUnregister()
    {
        AotSettingRegistry.Clear();
        try
        {
            var firstProvider = new MockSettingDescriptorProvider(typeof(FirstRouteTarget).FullName!);
            var secondProvider = new MockSettingDescriptorProvider(typeof(FirstRouteTarget).FullName!);
            var firstAccessor = new StrictAccessor(typeof(FirstRouteTarget), "first");
            var secondAccessor = new StrictAccessor(typeof(FirstRouteTarget), "second");
            AotSettingRegistry.RegisterProvider(firstProvider, firstAccessor);
            AotSettingRegistry.RegisterProvider(secondProvider, secondAccessor);
            var target = new FirstRouteTarget();
            Assert.Equal("first", AotSettingRegistry.Accessor!.GetValue(target, "Value"));
            AotSettingRegistry.Accessor!.SetValue(target, "Value", "x");
            Assert.Equal(1, firstAccessor.Writes);
            Assert.Equal(0, secondAccessor.Writes);
            AotSettingRegistry.UnregisterProvider(firstProvider);
            Assert.Equal("second", AotSettingRegistry.Accessor!.GetValue(target, "Value"));
        }
        finally { AotSettingRegistry.Clear(); }
    }

    private sealed class FirstRouteTarget { }
    private sealed class SecondRouteTarget { }

    private sealed class StrictAccessor(Type targetType, object? initialValue) : IPropertyValueAccessor
    {
        public int Writes { get; private set; }
        public object? GetValue(object target, string propertyName)
        {
            if (target.GetType() != targetType) throw new InvalidOperationException("Wrong target");
            return initialValue;
        }
        public void SetValue(object target, string propertyName, object? value)
        {
            if (target.GetType() != targetType) throw new InvalidOperationException("Wrong target");
            Writes++;
        }
        public object? GetEnumValue(string typeName, string value) => null;
    }

    [Fact]
    public void ReflectionAccessor_ResolvesKnownEnumTypeAndRejectsInvalidNames()
    {
        IPropertyValueAccessor accessor = new ReflectionPropertyAccessor();
        Assert.Equal(DayOfWeek.Friday, accessor.GetEnumValue(typeof(DayOfWeek), "Friday"));
        Assert.Null(accessor.GetEnumValue(typeof(DayOfWeek), "Invalid"));
        Assert.Null(accessor.GetEnumValue(typeof(string), "Invalid"));
    }

    [Fact]
    public void UnregisterProvider_RemovesItsSeparateAccessor()
    {
        AotSettingRegistry.Clear();
        try
        {
            var provider = new AutoSettingUI.Core.Providers.ReflectionSettingDescriptorProvider();
            var accessor = new ReflectionPropertyAccessor();
            AotSettingRegistry.RegisterProvider(provider, accessor);
            AotSettingRegistry.RegisterProvider(provider, accessor);
            AotSettingRegistry.UnregisterProvider(provider);
            Assert.Null(AotSettingRegistry.Provider);
            Assert.Null(AotSettingRegistry.Accessor);
        }
        finally { AotSettingRegistry.Clear(); }
    }

    [Fact]
    public void UnregisterProvider_KeepsSharedAccessorUntilLastOwnerIsRemoved()
    {
        AotSettingRegistry.Clear();
        try
        {
            var first = new AutoSettingUI.Core.Providers.ReflectionSettingDescriptorProvider();
            var second = new AutoSettingUI.Core.Providers.ReflectionSettingDescriptorProvider();
            var accessor = new ReflectionPropertyAccessor();
            AotSettingRegistry.RegisterProvider(first, accessor);
            AotSettingRegistry.RegisterProvider(second, accessor);
            AotSettingRegistry.UnregisterProvider(first);
            Assert.Same(accessor, AotSettingRegistry.Accessor);
            AotSettingRegistry.UnregisterProvider(second);
            Assert.Null(AotSettingRegistry.Accessor);
        }
        finally { AotSettingRegistry.Clear(); }
    }

    [Fact]
    public void UnregisterProvider_DoesNotRemoveLegacyAccessor()
    {
        AotSettingRegistry.Clear();
        try
        {
            var provider = new AutoSettingUI.Core.Providers.ReflectionSettingDescriptorProvider();
            var accessor = new ReflectionPropertyAccessor();
            AotSettingRegistry.Accessor = accessor;
            AotSettingRegistry.RegisterProvider(provider, accessor);
            AotSettingRegistry.UnregisterProvider(provider);
            Assert.Same(accessor, AotSettingRegistry.Accessor);
        }
        finally { AotSettingRegistry.Clear(); }
    }

    [Fact]
    public void ExplicitSharedAccessorDoesNotRegisterProviderAsAnExtraAccessor()
    {
        AotSettingRegistry.Clear();
        try
        {
            var first = new MockSettingDescriptorProvider("First");
            var second = new MockSettingDescriptorProvider("Second");
            var accessor = new ReflectionPropertyAccessor();
            AotSettingRegistry.RegisterProvider(first, accessor);
            AotSettingRegistry.RegisterProvider(second, accessor);
            Assert.Same(accessor, AotSettingRegistry.Accessor);
            AotSettingRegistry.UnregisterProvider(first);
            Assert.Same(accessor, AotSettingRegistry.Accessor);
            AotSettingRegistry.UnregisterProvider(second);
            Assert.Null(AotSettingRegistry.Accessor);
        }
        finally { AotSettingRegistry.Clear(); }
    }

    [Fact]
    public void UnregisterProvider_PreservesUnrelatedLegacyProviderAndAccessor()
    {
        AotSettingRegistry.Clear();
        try
        {
            var registered = new MockSettingDescriptorProvider("Registered");
            var legacy = new MockSettingDescriptorProvider("Legacy");
            var accessor = new ReflectionPropertyAccessor();
            AotSettingRegistry.RegisterProvider(registered);
            AotSettingRegistry.Provider = legacy;
            AotSettingRegistry.Accessor = accessor;
            AotSettingRegistry.UnregisterProvider(registered);
            Assert.Same(legacy, AotSettingRegistry.Provider);
            Assert.Same(accessor, AotSettingRegistry.Accessor);
        }
        finally { AotSettingRegistry.Clear(); }
    }

    [Fact]
    public void RegisterProvider_AddsProviderToList()
    {
        AotSettingRegistry.Clear();
        var provider = new MockSettingDescriptorProvider();

        AotSettingRegistry.RegisterProvider(provider);

        var allProviders = AotSettingRegistry.GetAllProviders();
        Assert.Single(allProviders);
        Assert.Contains(provider, allProviders);
        AotSettingRegistry.Clear();
    }

    [Fact]
    public void RegisterProvider_DoesNotAddDuplicate()
    {
        AotSettingRegistry.Clear();
        var provider = new MockSettingDescriptorProvider();

        AotSettingRegistry.RegisterProvider(provider);
        AotSettingRegistry.RegisterProvider(provider);

        var allProviders = AotSettingRegistry.GetAllProviders();
        Assert.Single(allProviders);
        AotSettingRegistry.Clear();
    }

    [Fact]
    public void RegisterProvider_MultipleProviders_AllRegistered()
    {
        AotSettingRegistry.Clear();
        var provider1 = new MockSettingDescriptorProvider("Type1");
        var provider2 = new MockSettingDescriptorProvider("Type2");
        var provider3 = new MockSettingDescriptorProvider("Type3");

        AotSettingRegistry.RegisterProvider(provider1);
        AotSettingRegistry.RegisterProvider(provider2);
        AotSettingRegistry.RegisterProvider(provider3);

        var allProviders = AotSettingRegistry.GetAllProviders();
        Assert.Equal(3, allProviders.Count);
        Assert.Contains(provider1, allProviders);
        Assert.Contains(provider2, allProviders);
        Assert.Contains(provider3, allProviders);
        AotSettingRegistry.Clear();
    }

    [Fact]
    public void Provider_ReturnsCompositeProvider_WhenMultipleRegistered()
    {
        AotSettingRegistry.Clear();
        var provider1 = new MockSettingDescriptorProvider("Type1");
        var provider2 = new MockSettingDescriptorProvider("Type2");

        AotSettingRegistry.RegisterProvider(provider1);
        AotSettingRegistry.RegisterProvider(provider2);

        var provider = AotSettingRegistry.Provider;
        Assert.NotNull(provider);
        Assert.True(provider.HasDescriptor("Type1"));
        Assert.True(provider.HasDescriptor("Type2"));
        AotSettingRegistry.Clear();
    }

    [Fact]
    public void Provider_GetDescriptor_SearchesAllProviders()
    {
        AotSettingRegistry.Clear();
        var provider1 = new MockSettingDescriptorProvider("Type1");
        var provider2 = new MockSettingDescriptorProvider("Type2");

        AotSettingRegistry.RegisterProvider(provider1);
        AotSettingRegistry.RegisterProvider(provider2);

        var provider = AotSettingRegistry.Provider;
        Assert.NotNull(provider);
        
        var descriptor1 = provider.GetDescriptor("Type1");
        Assert.NotNull(descriptor1);
        Assert.Equal("Type1", descriptor1.TypeName);
        
        var descriptor2 = provider.GetDescriptor("Type2");
        Assert.NotNull(descriptor2);
        Assert.Equal("Type2", descriptor2.TypeName);
        
        AotSettingRegistry.Clear();
    }

    [Fact]
    public void Provider_GetAllDescriptors_CombinesAllProviders()
    {
        AotSettingRegistry.Clear();
        var provider1 = new MockSettingDescriptorProvider("Type1");
        var provider2 = new MockSettingDescriptorProvider("Type2");

        AotSettingRegistry.RegisterProvider(provider1);
        AotSettingRegistry.RegisterProvider(provider2);

        var provider = AotSettingRegistry.Provider;
        Assert.NotNull(provider);
        
        var allDescriptors = provider.GetAllDescriptors();
        Assert.Equal(2, allDescriptors.Count);
        
        AotSettingRegistry.Clear();
    }

    [Fact]
    public void UnregisterProvider_RemovesProvider()
    {
        AotSettingRegistry.Clear();
        var provider1 = new MockSettingDescriptorProvider("Type1");
        var provider2 = new MockSettingDescriptorProvider("Type2");

        AotSettingRegistry.RegisterProvider(provider1);
        AotSettingRegistry.RegisterProvider(provider2);

        AotSettingRegistry.UnregisterProvider(provider1);

        var allProviders = AotSettingRegistry.GetAllProviders();
        Assert.Single(allProviders);
        Assert.Contains(provider2, allProviders);
        AotSettingRegistry.Clear();
    }

    [Fact]
    public void Clear_RemovesAllProviders()
    {
        AotSettingRegistry.Clear();
        var provider1 = new MockSettingDescriptorProvider("Type1");
        var provider2 = new MockSettingDescriptorProvider("Type2");

        AotSettingRegistry.RegisterProvider(provider1);
        AotSettingRegistry.RegisterProvider(provider2);

        AotSettingRegistry.Clear();

        var allProviders = AotSettingRegistry.GetAllProviders();
        Assert.Empty(allProviders);
    }

    [Fact]
    public void Provider_Set_AddsToProviderList()
    {
        AotSettingRegistry.Clear();
        var provider = new MockSettingDescriptorProvider("Type1");

        AotSettingRegistry.Provider = provider;

        var allProviders = AotSettingRegistry.GetAllProviders();
        Assert.Single(allProviders);
        Assert.Contains(provider, allProviders);
        AotSettingRegistry.Clear();
    }

    private sealed class MockSettingDescriptorProvider : ISettingDescriptorProvider, IPropertyValueAccessor
    {
        private readonly string _typeName;

        public MockSettingDescriptorProvider(string typeName = "MockType")
        {
            _typeName = typeName;
        }

        public SettingClassDescriptor? GetDescriptor(Type type) => GetDescriptor(type.FullName ?? type.Name);

        public SettingClassDescriptor? GetDescriptor(string typeName)
        {
            if (typeName == _typeName)
            {
                return new SettingClassDescriptor(_typeName, _typeName, null, [], []);
            }
            return null;
        }

        public IReadOnlyList<SettingClassDescriptor> GetAllDescriptors()
        {
            return [new SettingClassDescriptor(_typeName, _typeName, null, [], [])];
        }

        public bool HasDescriptor(Type type) => HasDescriptor(type.FullName ?? type.Name);

        public bool HasDescriptor(string typeName) => typeName == _typeName;

        public object? GetValue(object target, string propertyName) => null;

        public void SetValue(object target, string propertyName, object? value) { }

        public object? GetEnumValue(string typeName, string value) => null;
    }
}
