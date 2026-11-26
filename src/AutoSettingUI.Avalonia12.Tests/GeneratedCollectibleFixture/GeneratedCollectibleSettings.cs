using AutoSettingUI.Avalonia.Attributes;
using AutoSettingUI.Core.Attributes;

[SettingUI]
public sealed class GeneratedCollectibleSettings
{
    [NumericUpDown(Minimum = 1, Maximum = 128)]
    public int Samples { get; set; } = 16;
    public GeneratedMode Mode { get; set; } = GeneratedMode.First;
}

public enum GeneratedMode { First, Second }
