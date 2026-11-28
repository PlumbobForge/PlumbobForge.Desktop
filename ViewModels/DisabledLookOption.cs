using PlumbobForge.Desktop.Services.Localization;

namespace PlumbobForge.Desktop.ViewModels;

// One choice in Settings > Accessibility for how sets and Mods folders the active configuration leaves out look.
public sealed class DisabledLookOption
{
    public const string Dimmed = "Dimmed";
    public const string CrossedOut = "CrossedOut";
    public const string None = "None";

    public string Value { get; }
    public string LabelKey { get; }
    public string Label => LocalizationManager.Instance.GetString(LabelKey);

    public DisabledLookOption(string value, string labelKey)
    {
        Value = value;
        LabelKey = labelKey;
    }

    // Anything unknown (an older or hand-edited settings file) falls back to dimmed.
    public static string Normalize(string? value) => value is CrossedOut or None ? value : Dimmed;
}
