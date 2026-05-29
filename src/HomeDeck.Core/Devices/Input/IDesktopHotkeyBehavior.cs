namespace HomeDeck.Core.Devices.Input;

/// <summary>
/// Optional host hook for special handling around desktop hotkeys (e.g. Win+D).
/// </summary>
public interface IDesktopHotkeyBehavior
{
    void CaptureBeforeDesktopHotkey();
    void RestoreAfterDesktopHotkey();
}

