namespace HomeDeck.Core.Devices.Input;

public interface IKeyboardSimulator
{
    void Tap(VirtualKey key);

    /// <summary>
    /// Send a chord like <c>"Ctrl+Shift+M"</c> or <c>"Win+L"</c>.
    /// Modifiers are held while the final key is tapped.
    /// </summary>
    void SendHotkey(string hotkey);
}
