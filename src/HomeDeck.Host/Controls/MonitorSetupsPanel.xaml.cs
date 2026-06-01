using HomeDeck.Core.Devices.Display;
using HomeDeck.Host.ViewModels;

namespace HomeDeck.Host.Controls;

public partial class MonitorSetupsPanel : ContentView
{
    private ServerStatusViewModel? _vm;

    public MonitorSetupsPanel()
    {
        InitializeComponent();
    }

    public void Show(ServerStatusViewModel vm)
    {
        _vm = vm;
        Reload();
        IsVisible = true;
    }

    private void Reload()
    {
        if (_vm is null) return;
        MonitorsList.ItemsSource = _vm.Monitors.ToList();
        SetupsList.ItemsSource = _vm.SetupItems.ToList();
    }

    private void OnCloseClicked(object? sender, EventArgs e) => IsVisible = false;

    private void OnMonitorToggleClicked(object? sender, EventArgs e)
    {
        if (_vm is null) return;
        if (sender is Button btn && btn.BindingContext is MonitorInfo monitor)
        {
            var displays = IPlatformApplication.Current?.Services
                .GetService<IDisplayController>();
            if (displays is not null)
            {
                displays.ToggleMonitor(monitor.DeviceName);
                _vm.Refresh();
                Reload();
            }
        }
    }

    private void OnApplySetupClicked(object? sender, EventArgs e)
    {
        if (_vm is null) return;
        if (sender is Button btn && btn.BindingContext is MonitorSetupItem item)
        {
            _ = ApplyAsync(item.Id);
        }
    }

    private async Task ApplyAsync(string setupId)
    {
        if (_vm is null) return;
        await _vm.ApplySetupAsync(setupId).ConfigureAwait(false);
        MainThread.BeginInvokeOnMainThread(Reload);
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
                await _vm.RenameSetupAsync(item.Id, name).ConfigureAwait(false);
                MainThread.BeginInvokeOnMainThread(Reload);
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
                await _vm.DeleteSetupAsync(item.Id).ConfigureAwait(false);
                MainThread.BeginInvokeOnMainThread(Reload);
            }
        }
    }

    private async void OnSaveSetupClicked(object? sender, EventArgs e)
    {
        if (_vm is null) return;
        var name = SetupNameEntry.Text?.Trim();
        if (string.IsNullOrWhiteSpace(name)) return;
        _vm.SetupDraftName = name;
        await _vm.SaveSetupAsync().ConfigureAwait(false);
        SetupNameEntry.Text = string.Empty;
        MainThread.BeginInvokeOnMainThread(Reload);
    }
}
