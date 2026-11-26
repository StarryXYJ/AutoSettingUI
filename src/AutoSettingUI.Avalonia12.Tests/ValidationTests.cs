using AutoSettingUI.Core.Attributes;
using AutoSettingUI.Extension.Shared;
using NUnit.Framework;

namespace AutoSettingUI.Avalonia12.Tests;

public class ValidationTests
{
    private sealed class Settings
    {
        [Validation(MinValue = 1, MaxValue = 10)]
        public int Range { get; set; }

        [Validation(ValidateMethod = "Missing")]
        public int MissingMethod { get; set; }
    }

    [Test]
    public void ValidationPreservesRangeAndFallbackBehavior()
    {
        var settings = new Settings();
        var range = typeof(Settings).GetProperty(nameof(Settings.Range))!;
        Assert.That(ValidationHelper.ValidateValue(range, "5", settings, out _), Is.True);
        Assert.That(ValidationHelper.ValidateValue(range, "11", settings, out _), Is.False);
        var missing = typeof(Settings).GetProperty(nameof(Settings.MissingMethod))!;
        Assert.That(ValidationHelper.ValidateValue(missing, "invalid", settings, out _), Is.True);
    }
}
