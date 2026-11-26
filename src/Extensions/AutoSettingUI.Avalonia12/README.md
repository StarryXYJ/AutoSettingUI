# AutoSettingUI.Avalonia12

Avalonia 12 build of the AutoSettingUI Avalonia panel. Use this package instead
of `AutoSettingUI.Avalonia` with Avalonia 12. The two packages share the same
assembly and must not be referenced together. Existing namespaces and the
`avares://AutoSettingUI.Avalonia/Themes/Generic.axaml` theme URI are unchanged.

For project-scoped or collectible settings, clear `Targets` (or remove the
objects from its observable collection) before unloading their load context.
If the panel was given a project-owned descriptor provider or property accessor,
the host must also release those references and any other project-owned objects.
Custom control factories and collection editors are responsible for their own
bindings, subscriptions, and cleanup.

See the [project documentation](https://github.com/StarryXYJ/AutoSettingUI)
for usage.
