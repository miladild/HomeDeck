using HomeDeck.Core.Devices.Display;
using HomeDeck.Host.ViewModels;

namespace HomeDeck.Host.Controls;

public partial class MonitorSetupsPanel : ContentView
{
    private ServerStatusViewModel? _vm;

    public MonitorSetupsPanel()
    {
        InitializeComponent();
        Loaded += (_, _) => { if (IsVisible) Subscribe(); };
        Unloaded += (_, _) => Unsubscribe();
    }

    public void Show(ServerStatusViewModel vm)
    {
        _vm = vm;
        Subscribe();
        Reload();
        IsVisible = true;
    }

    /// <summary>While the panel is visible, the monitor list follows the deck. The view model raises it on the UI thread.</summary>
    private void Subscribe()
    {
        Unsubscribe();
        if (_vm is not null) _vm.DeckChanged += OnDeckChanged;
    }

    private void Unsubscribe()
    {
        if (_vm is not null) _vm.DeckChanged -= OnDeckChanged;
    }

    private void OnDeckChanged(object? sender, EventArgs e) => Reload();

    private void Reload()
    {
        if (_vm is null) return;
        try
        {
            var monitors = _vm.Monitors;
            var attached = monitors.Count(m => m.IsAttached);
            MonitorsList.ItemsSource = monitors.Select(m => MonitorRow.From(m, attached)).ToList();
            SetupsList.ItemsSource = _vm.SetupItems;
            StatusLabel.Text = _vm.ActionMessage;
            StatusLabel.IsVisible = !string.IsNullOrEmpty(_vm.ActionMessage);
        }
        catch (Exception ex)
        {
            // Reached from event handlers: a locked setup file or a failed display query is shown, not thrown.
            StatusLabel.Text = $"Could not refresh the monitor list: {ex.Message}";
            StatusLabel.IsVisible = true;
        }
    }

    private void OnCloseClicked(object? sender, EventArgs e)
    {
        Unsubscribe();
        IsVisible = false;
    }

    private async void OnMonitorToggleClicked(object? sender, EventArgs e)
    {
        if (_vm is null) return;
        if (sender is Button { BindingContext: MonitorRow { CanToggle: true } monitor })
        {
            // "Turn off" is drawn for an attached monitor, so the click asks for the opposite state.
            await _vm.SetMonitorAsync(monitor.DeviceName, enable: !monitor.IsAttached);
            Reload();
        }
    }

    private async void OnApplySetupClicked(object? sender, EventArgs e)
    {
        if (_vm is null) return;
        if (sender is Button { BindingContext: MonitorSetupItem item })
        {
            await _vm.ApplySetupAsync(item.Id);
            Reload();
        }
    }

    private async void OnRenameSetupClicked(object? sender, EventArgs e)
    {
        if (_vm is null) return;
        if (sender is Button btn && btn.BindingContext is MonitorSetupItem item)
        {
            var page = Application.Current?.Windows.FirstOrDefault()?.Page;
            if (page is null) return;
            var name = await page.DisplayPromptAsync("Rename Setup", "New name:", "Rename", "Cancel", item.Name);
            if (!string.IsNullOrWhiteSpace(name))
            {
                await _vm.RenameSetupAsync(item.Id, name);
                Reload();
            }
        }
    }

    private async void OnDeleteSetupClicked(object? sender, EventArgs e)
    {
        if (_vm is null) return;
        if (sender is Button btn && btn.BindingContext is MonitorSetupItem item)
        {
            var page = Application.Current?.Windows.FirstOrDefault()?.Page;
            if (page is null) return;
            var ok = await page.DisplayAlertAsync("Delete Setup", $"Delete '{item.Name}'?", "Delete", "Cancel");
            if (ok)
            {
                await _vm.DeleteSetupAsync(item.Id);
                Reload();
            }
        }
    }

    private async void OnSaveSetupClicked(object? sender, EventArgs e)
    {
        if (_vm is null) return;
        var name = SetupNameEntry.Text?.Trim();
        if (string.IsNullOrWhiteSpace(name)) return;
        await _vm.SaveSetupAsync(name);
        SetupNameEntry.Text = string.Empty;
        Reload();
    }
}

/// <summary>One monitor in the list. The primary monitor and the last attached one are never offered "Turn off".</summary>
public sealed record MonitorRow(string DeviceName, string FriendlyName, bool IsAttached, string Detail, string ToggleText, bool CanToggle)
{
    public static MonitorRow From(MonitorInfo monitor, int attachedCount) => new(
        monitor.DeviceName,
        monitor.FriendlyName,
        monitor.IsAttached,
        string.Join(" · ", new[] { monitor.ConnectorKind, monitor.IsPrimary ? "★ Primary" : null }.Where(part => !string.IsNullOrEmpty(part))),
        monitor.IsAttached ? "Turn off" : "Turn on",
        !monitor.IsAttached || (!monitor.IsPrimary && attachedCount > 1));
}
