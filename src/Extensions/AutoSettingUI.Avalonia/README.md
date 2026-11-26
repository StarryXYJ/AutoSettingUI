# AutoSettingUI.Avalonia

Avalonia UI implementation for **AutoSettingUI** - Declarative settings UI controls for Avalonia applications.

[![NuGet](https://img.shields.io/nuget/v/AutoSettingUI.Avalonia.svg)](https://www.nuget.org/packages/AutoSettingUI.Avalonia/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

## Installation

```xml
<PackageReference Include="AutoSettingUI.Avalonia" />
```

For project-scoped or collectible settings, clear `Targets` before unloading the
project load context. Release any project-owned descriptor provider, property
accessor, and custom editor resources held by the host as well.
Target `PropertyChanged` notifications may be raised on a background thread;
the panel posts the UI update to the dispatcher. Mutate target collections on
the UI thread.

## Documentation

For full documentation, examples, and usage guides, visit the [GitHub repository](https://github.com/StarryXYJ/AutoSettingUI).

## License

MIT
