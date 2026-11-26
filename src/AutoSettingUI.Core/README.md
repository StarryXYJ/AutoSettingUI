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

## Documentation

For full documentation, examples, and usage guides, visit the [GitHub repository](https://github.com/StarryXYJ/AutoSettingUI).

## License

MIT
