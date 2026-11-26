# AutoSettingUI.Extension.Shared

Shared utilities and helpers for **AutoSettingUI** framework extensions. This package contains common code used by all UI framework implementations (Avalonia, Ursa, WPF).

[![NuGet](https://img.shields.io/nuget/v/AutoSettingUI.Extension.Shared.svg)](https://www.nuget.org/packages/AutoSettingUI.Extension.Shared/)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

## Installation

```xml
<PackageReference Include="AutoSettingUI.Extension.Shared" />
```

> **Note:** This package is typically installed automatically as a dependency of the framework-specific packages.

Delegate buttons observe `Task`, `Task<T>`, `ValueTask` and `ValueTask<T>` results.
Each click reads the current delegate from the target property; a null delegate
does nothing.
Async failures are written using `Debug.WriteLine` (which is omitted in builds
without `DEBUG`); repeated clicks can execute concurrently. Use a task-returning
delegate instead of `async void` when the failure must be observed. Handling
`ValueTask<T>` uses reflection and has not been verified with trimming or Native AOT.

## Documentation

For full documentation, examples, and usage guides, visit the [GitHub repository](https://github.com/StarryXYJ/AutoSettingUI).

## License

MIT
