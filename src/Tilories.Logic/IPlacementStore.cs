namespace Tilories.Logic;

public interface IPlacementStore
{
    bool Paused { get; set; }
    int DefaultRestoreDelayMs { get; set; }
    bool DebugLog { get; }

    /// <summary>Snapshot of saved apps keyed by lowercase process name.</summary>
    IReadOnlyDictionary<string, SavedPlacement> Apps { get; }
    IReadOnlyCollection<string> IgnoredProcesses { get; }

    bool TryGet(string process, out SavedPlacement placement);

    /// <summary>Saves a placement; keeps the existing RestoreDelayMs of the entry (the value on the argument is ignored).</summary>
    void Put(string process, SavedPlacement placement);
    bool Remove(string process);
    void SetRestoreDelay(string process, int? delayMs);

    void Ignore(string process);
    void Unignore(string process);
    bool IsIgnored(string process);

    event EventHandler? Changed;
}
