# AOT & Source Generator Guide

`AutoSettingUI.Generator` is a **Roslyn Incremental Source Generator** that generates descriptor lookup and property access code. Other UI paths still use reflection; Native AOT and trimming have not been verified for every control and scenario.

---

## How It Works

At build time, the generator:

1. Finds every class in your project decorated with `[SettingUI]`.
2. For each class, it generates:
   - A private registration method that builds a `SettingClassDescriptor` with literal values.
   - A `case "PropertyName": return instance.PropertyName;` branch in `GetValue`.
   - A `case "PropertyName": instance.PropertyName = (T)value!;` branch in `SetValue`.
3. Emits a single file `GeneratedSettingProvider.g.cs` into your project.

The generated class implements **both** `ISettingDescriptorProvider` and `IPropertyValueAccessor`.

---

## Referencing the Generator

Add the generator as an analyzer to the project containing the settings classes, for example using the NuGet package:

```xml
<PackageReference Include="AutoSettingUI.Generator" PrivateAssets="all" />
```

Alternatively, reference the generator project directly:

```xml
<ItemGroup>
  <ProjectReference Include="path\to\AutoSettingUI.Generator.csproj"
                    OutputItemType="Analyzer"
                    ReferenceOutputAssembly="false" />
</ItemGroup>
```

---

## Enabling AOT in Your App

### 1. Inject the Generated Provider

Both `DescriptorProvider` and `PropertyAccessor` should point to the same `GeneratedSettingProvider` instance:

```csharp
var provider = new AutoSettingUI.Generated.GeneratedSettingProvider();

// Avalonia / Ursa
panel.DescriptorProvider = provider;
panel.PropertyAccessor   = provider;

// WPF uses the same DescriptorProvider and PropertyAccessor properties.
```

### 2. Set AOT flags in your App's `.csproj`

```xml
<PropertyGroup>
  <PublishAot>true</PublishAot>
  <PublishTrimmed>true</PublishTrimmed>
</PropertyGroup>
```

---

## What Requires Reflection Still

Even when using `GeneratedSettingProvider`, the following paths still use reflection and are not AOT-safe:

| Feature                               | Where                        | Notes                                                                                                 |
| ------------------------------------- | ---------------------------- | ----------------------------------------------------------------------------------------------------- |
| `[ControlBinding]` custom controls    | Avalonia / Ursa / WPF panels | `Type.GetType()`, `GetMethod()`, `GetField()` are still used to instantiate and bind custom controls. |
| `[ItemsSource]` resolution            | All panels                   | The items source is resolved via `Type.GetType()` + member lookup.                                    |
| `ValueTask<T>` command results       | All panels                   | Uses reflection to obtain a `Task`; trimming and Native AOT have not been verified.                    |

These examples do not cover every reflection path. Publish and test the actual application with its selected controls and inspect trimming warnings before relying on Native AOT.

---

## Inspecting the Generated Code

To view the generated file, enable emitting source generator output in your MSBuild properties:

```xml
<PropertyGroup>
  <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
  <CompilerGeneratedFilesOutputPath>$(BaseIntermediateOutputPath)Generated</CompilerGeneratedFilesOutputPath>
</PropertyGroup>
```

The file will appear at:
```
obj/Debug/net9.0/Generated/AutoSettingUI.Generator/AutoSettingUI.Generator.Incremental.AutoSettingGenerator/GeneratedSettingProvider.g.cs
```
