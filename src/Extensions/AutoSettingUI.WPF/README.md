# AutoSettingUI.WPF

WPF implementation for **AutoSettingUI** - Declarative settings UI controls for Windows Presentation Foundation applications.

[![NuGet](https://img.shields.io/nuget/v/AutoSettingUI.WPF.svg)](https://www.nuget.org/packages/AutoSettingUI.WPF/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

## Installation

```xml
<PackageReference Include="AutoSettingUI.WPF" />
```

Clear `Targets` before discarding project-scoped settings. The panel releases
its form and subscriptions, but WPF itself can retain loaded assemblies in
process-wide XAML caches; collectible assembly unloading is not guaranteed.
Target `PropertyChanged` notifications may be raised on a background thread;
the panel posts the UI update to the dispatcher. Mutate target collections on
the UI thread.

## Documentation

For full documentation, examples, and usage guides, visit the [GitHub repository](https://github.com/StarryXYJ/AutoSettingUI).

## License

MIT
