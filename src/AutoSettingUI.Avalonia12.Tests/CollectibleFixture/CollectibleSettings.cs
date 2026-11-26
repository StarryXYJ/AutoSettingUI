using System.ComponentModel;
using AutoSettingUI.Core.Attributes;
using AutoSettingUI.Avalonia.Attributes;

[SettingUI]
public sealed class CollectibleSettings : INotifyPropertyChanged
{
    private int _samples = 16;
    private double _scale = 1.5;
    private bool _enabled = true;
    private double _custom = 4;
    [NumericUpDown(Minimum = 1, Maximum = 128)]
    public int Samples { get => _samples; set { _samples = value; PropertyChanged?.Invoke(this, new(nameof(Samples))); } }
    [NumericUpDown(Minimum = 0, Maximum = 10)]
    public double Scale { get => _scale; set { _scale = value; PropertyChanged?.Invoke(this, new(nameof(Scale))); } }
    [CheckBox]
    public bool Enabled { get => _enabled; set { _enabled = value; PropertyChanged?.Invoke(this, new(nameof(Enabled))); } }
    [ControlBinding(typeof(global::Avalonia.Controls.Slider), "Value")]
    public double Custom { get => _custom; set { _custom = value; PropertyChanged?.Invoke(this, new(nameof(Custom))); } }
    public bool PlainToggle { get; set; } = true;
    public string Name { get; set; } = "Before";
    public FixtureMode Mode { get; set; } = FixtureMode.First;
    [CollectionEditor]
    public List<CollectibleItem> Items { get; set; } = [new()];
    [Hide]
    public int SubscriberCount => PropertyChanged?.GetInvocationList().Length ?? 0;
    public event PropertyChangedEventHandler? PropertyChanged;
}

public enum FixtureMode { First, Second }

public sealed class CollectibleItem : INotifyPropertyChanged
{
    private string _name = "Item before";
    public string Name { get => _name; set { _name = value; PropertyChanged?.Invoke(this, new(nameof(Name))); } }
    public event PropertyChangedEventHandler? PropertyChanged;
}
