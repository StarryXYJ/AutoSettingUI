using System.ComponentModel;
using AutoSettingUI.Core.Attributes;
using AutoSettingUI.Ursa.Attributes;
[SettingUI]
public sealed class UrsaCollectibleSettings : INotifyPropertyChanged
{
    private string _name = "Before";
    private int _samples = 16;
    public string Name { get => _name; set { _name = value; PropertyChanged?.Invoke(this, new(nameof(Name))); } }
    [NumericUpDown(Minimum = 1, Maximum = 128)]
    public int Samples { get => _samples; set { _samples = value; PropertyChanged?.Invoke(this, new(nameof(Samples))); } }
    [CollectionEditor]
    public List<UrsaCollectibleItem> Items { get; set; } = [new()];
    public event PropertyChangedEventHandler? PropertyChanged;
}

public sealed class UrsaCollectibleItem
{
    public string Name { get; set; } = "Item before";
}

[SettingUI]
public sealed class AvaloniaCollectibleSettings : INotifyPropertyChanged
{
    private int _samples = 16;
    [AutoSettingUI.Avalonia.Attributes.NumericUpDown(Minimum = 1, Maximum = 128)]
    public int Samples { get => _samples; set { _samples = value; PropertyChanged?.Invoke(this, new(nameof(Samples))); } }
    [CollectionEditor]
    public List<UrsaCollectibleItem> Items { get; set; } = [new()];
    public event PropertyChangedEventHandler? PropertyChanged;
}
