using System;
using System.Globalization;
using System.Linq;
using Lithium.Core;

int failed = 0;

void Check(bool condition, string name)
{
    if (!condition)
        failed++;
    Console.WriteLine((condition ? "ok    " : "FAIL  ") + name);
}

SettingsSnapshot Sample()
{
    var settings = new SettingsSnapshot { Preset = Preset.Custom, RenderScale = 0.7f, IdleFps = 30 };
    foreach (string id in OptimizationIds.All)
        settings.Enabled[id] = id != OptimizationIds.HalfTextures;
    return settings;
}

// ValueOverride
{
    int value = 5;
    var setting = new ValueOverride<int>(() => value, v => value = v);
    setting.Hold(1);
    Check(value == 1, "override applies");
    setting.Hold(2);
    setting.Release();
    Check(value == 5, "override restores the original after being changed twice");
    setting.Release();
    Check(value == 5, "releasing twice is harmless");

    setting.Hold(1);
    value = 9;
    setting.Maintain();
    Check(value == 1, "override is re-applied after an external write");
    setting.Release();
    Check(value == 9, "the newer external value is the one restored");

    setting.Hold(1);
    value = 7;
    setting.Release();
    Check(value == 7, "an external write just before release is kept");

    setting.Hold(1);
    for (int i = 0; i < ValueOverride<int>.ConflictLimit; i++)
    {
        value = 9;
        setting.Maintain();
    }

    Check(setting.InConflict && value == 9, "gives up after repeated external writes");
    setting.Release();
    Check(value == 9, "conflicting value is left alone");
    setting.ForgetConflict();
    setting.Hold(1);
    setting.Maintain();
    Check(!setting.InConflict && value == 1, "a forgotten conflict can be retried");
    setting.Release();

    float clamped = 0.95f;
    var scale = new ValueOverride<float>(() => clamped, v => clamped = Math.Max(0.6f, v));
    scale.Hold(0.5f);
    scale.Maintain();
    Check(!scale.InConflict && clamped == 0.6f, "a value clamped by the engine is not seen as a conflict");
    scale.Release();
    Check(clamped == 0.95f, "clamped override still restores");
}

// Settings export and import
{
    string text = SettingsText.Write(Sample());
    Check(SettingsText.TryRead(text, out SettingsSnapshot read, out _) && read.Preset == Preset.Custom &&
          Math.Abs(read.RenderScale - 0.7f) < 0.001f && read.IdleFps == 30 &&
          !read.Enabled[OptimizationIds.HalfTextures] && read.Enabled[OptimizationIds.IdleCap], "export round-trips");

    CultureInfo previous = CultureInfo.CurrentCulture;
    CultureInfo.CurrentCulture = new CultureInfo("de-DE");
    Check(SettingsText.Write(Sample()) == text && SettingsText.TryRead(text, out _, out _), "export ignores the system language");
    CultureInfo.CurrentCulture = previous;

    bool Rejects(string input) => !SettingsText.TryRead(input, out SettingsSnapshot result, out string error) && result == null && !string.IsNullOrEmpty(error);
    Check(Rejects(null) && Rejects("") && Rejects("hello"), "unrelated text is rejected");
    Check(Rejects(text.Replace("0.70", "5")), "out of range render scale is rejected");
    Check(Rejects(text.Replace("0.70", "NaN")), "NaN render scale is rejected");
    Check(Rejects(text.Replace("IdleFps=30", "IdleFps=1")), "out of range idle frame rate is rejected");
    Check(Rejects(text.Replace("Custom", "Turbo")) && Rejects(text.Replace("Custom", "42")), "unknown preset is rejected");
    Check(Rejects(text.Replace("IdleCap=on", "IdleCap=maybe")), "bad switch value is rejected");
    Check(Rejects(text.Replace("IdleCap=on", "")), "missing setting is rejected");
    Check(Rejects(text + "IdleFps=30"), "duplicate setting is rejected");
    Check(SettingsText.TryRead(text.Replace("\r\n", "\n"), out _, out _), "line endings do not matter");
}

// Presets
{
    Preset[] named = { Preset.Balanced, Preset.Performance, Preset.LowEnd };
    Check(PresetDefinition.For(Preset.Custom) == null, "Custom has no fixed values");
    Check(named.All(p => PresetDefinition.For(p).Enabled.All(OptimizationIds.All.Contains)), "presets only name real optimizations");
    Check(named.All(p => PresetDefinition.For(p).RenderScale >= SettingsSnapshot.MinRenderScale &&
                         PresetDefinition.For(p).RenderScale <= SettingsSnapshot.MaxRenderScale), "preset values are in range");
    string[] visible = { OptimizationIds.SpectatorCamera, OptimizationIds.ScreenCopies, OptimizationIds.RenderScale, OptimizationIds.HalfTextures };
    Check(!visible.Any(PresetDefinition.For(Preset.Balanced).Enabled.Contains), "Balanced does not change the picture");
}

// Frame history
{
    var window = new FrameWindow(100);
    Check(window.Average() == 0f && window.SlowestOnePercent() == 0f, "empty history reads as zero");
    for (int i = 0; i < 99; i++)
        window.Add(10f);
    window.Add(50f);
    Check(Math.Abs(window.Average() - 10.4f) < 0.001f && window.SlowestOnePercent() == 50f, "average and slowest 1%");
    for (int i = 0; i < 100; i++)
        window.Add(5f);
    Check(window.Count == 100 && window.Average() == 5f && window.SlowestOnePercent() == 5f, "old frames drop out");
}

// Comparison
{
    PairedComparison Compare(params (double? Off, double? On)[] rounds)
    {
        var comparison = new PairedComparison();
        foreach ((double? off, double? on) in rounds)
            comparison.Add(off, on);
        return comparison;
    }

    Check(Compare((10, 8), (10, 8.1), (10, 7.9), (10, 8), (10, 8), (10, 8)).Verdict == Verdict.Lower, "a steady drop counts");
    Check(Compare((10, 12), (10, 12), (10, 12)).Verdict == Verdict.Higher, "a regression is reported as one");
    Check(Compare((10, 9.9), (10, 10.1), (10, 9.8), (10, 10), (10, 9.9), (10, 10)).Verdict == Verdict.NoClearDifference, "small changes are noise");
    Check(Compare((10, 7), (10, 13), (10, 8), (10, 12), (10, 9), (10, 9)).Verdict == Verdict.NoClearDifference, "rounds that disagree are noise");
    Check(Compare((null, 8), (10, null), (0, 5), (10, 8)).Verdict == Verdict.Unavailable, "missing readings are never guessed");
    // real numbers from a run where nothing was changed
    Check(Compare((100, 107), (100, 84), (100, 98), (100, 102), (100, 94), (100, 100)).Verdict == Verdict.NoClearDifference, "the recorded control run shows no difference");
}

// Bottleneck
{
    Check(Bottleneck.Describe(0, 0, null, 0, 0, 0).StartsWith("Measuring"), "no frames yet");
    Check(Bottleneck.Describe(7, 5, 1, 0.3f, 1, 1).StartsWith("Nothing"), "waiting on the frame cap");
    Check(Bottleneck.Describe(14, 10, 13.5f, 0.3f, 1, 1).Contains("graphics card"), "GPU limited, even though the CPU waits");
    Check(Bottleneck.Describe(14, 0, null, 1, 9, 4).Contains("scripts"), "script limited");
}

Console.WriteLine(failed == 0 ? "All passed." : $"{failed} failed.");
return failed == 0 ? 0 : 1;
