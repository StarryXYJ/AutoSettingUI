# AutoSettingUI.Core

Core library for **AutoSettingUI** - A declarative settings UI framework for .NET that automatically generates settings panels from C# classes decorated with attributes.

[![NuGet](https://img.shields.io/nuget/v/AutoSettingUI.Core.svg)](https://www.nuget.org/packages/AutoSettingUI.Core/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

## Installation

```xml
<PackageReference Include="AutoSettingUI.Core" />
```

When multiple providers are registered, property reads and writes use the
accessor associated with the first provider that recognizes the target type.
A `null` value returned by that accessor is a valid result. If no registered
provider recognizes the target, the registry retains the legacy accessor
fallback behavior.

Registry operations are synchronized. `GetAllProviders()` returns a snapshot;
holding it also keeps its providers alive until the snapshot is released.
For collectible contexts, finish provider registration before requesting
`AssemblyLoadContext.Unload()` and do not register providers after unloading has
started. Registration racing with the unload event can miss automatic removal;
the host must serialize these operations or explicitly unregister the provider.

## Documentation

For full documentation, examples, and usage guides, visit the [GitHub repository](https://github.com/StarryXYJ/AutoSettingUI).

## License

MIT
