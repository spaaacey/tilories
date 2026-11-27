namespace Tilories.Logic;

public static class ProcessNameInput
{
    /// <summary>Normalises user-typed process name: trim, lowercase, append .exe if missing. Null if blank.</summary>
    public static string? Normalize(string? input)
    {
        var name = input?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(name)) return null;
        if (!name.EndsWith(".exe", StringComparison.Ordinal)) name += ".exe";
        return name == ".exe" ? null : name;
    }

    /// <summary>Parses restore-delay text; blank means null (use default). Returns false for invalid input.</summary>
    public static bool TryParseDelay(string? text, out int? delayMs)
    {
        delayMs = null;
        if (string.IsNullOrWhiteSpace(text)) return true;
        if (!int.TryParse(text.Trim(), out var v) || v < 0 || v > 600_000) return false;
        delayMs = v;
        return true;
    }
}
