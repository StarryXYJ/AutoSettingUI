using System.ComponentModel;
using AutoSettingUI.Core.Attributes;
[SettingUI]
public sealed class WpfCollectibleSettings : INotifyPropertyChanged
{
    private string _name = "Before";
    public string Name { get => _name; set { _name = value; PropertyChanged?.Invoke(this, new(nameof(Name))); } }
    public WpfFixtureMode Mode { get; set; }
    public bool Enabled { get; set; } = true;
    public event PropertyChangedEventHandler? PropertyChanged;
}
public enum WpfFixtureMode { First, Second }
