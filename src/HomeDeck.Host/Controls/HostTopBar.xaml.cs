using HomeDeck.Shared.Models;

namespace HomeDeck.Host.Controls;

public partial class HostTopBar : ContentView
{
    public static readonly BindableProperty EditingProperty =
        BindableProperty.Create(nameof(Editing), typeof(bool), typeof(HostTopBar), false, BindingMode.TwoWay, propertyChanged: OnEditingChanged);

    public static readonly BindableProperty ConnectedCountProperty =
        BindableProperty.Create(nameof(ConnectedCount), typeof(int), typeof(HostTopBar), 0);

    public static readonly BindableProperty HostAddressesProperty =
        BindableProperty.Create(nameof(HostAddresses), typeof(IReadOnlyList<string>), typeof(HostTopBar), default(IReadOnlyList<string>));

    public static readonly BindableProperty ClientsProperty =
        BindableProperty.Create(nameof(Clients), typeof(IList<ClientInfo>), typeof(HostTopBar), default(IList<ClientInfo>));

    public static readonly BindableProperty ServerFailureProperty =
        BindableProperty.Create(nameof(ServerFailure), typeof(string), typeof(HostTopBar), default(string), propertyChanged: OnServerFailureChanged);

    /// <summary>Why the server is not listening, or null when it is.</summary>
    public string? ServerFailure
    {
        get => (string?)GetValue(ServerFailureProperty);
        set => SetValue(ServerFailureProperty, value);
    }

    public bool Editing
    {
        get => (bool)GetValue(EditingProperty);
        set => SetValue(EditingProperty, value);
    }

    public int ConnectedCount
    {
        get => (int)GetValue(ConnectedCountProperty);
        set => SetValue(ConnectedCountProperty, value);
    }

    public IReadOnlyList<string> HostAddresses
    {
        get => (IReadOnlyList<string>)GetValue(HostAddressesProperty);
        set => SetValue(HostAddressesProperty, value);
    }

    public IList<ClientInfo> Clients
    {
        get => (IList<ClientInfo>)GetValue(ClientsProperty);
        set => SetValue(ClientsProperty, value);
    }

    public event EventHandler<bool>? EditToggled;

    public event EventHandler? PairPhoneRequested;

    public HostTopBar() => InitializeComponent();

    private void OnEditToggleClicked(object? sender, EventArgs e)
    {
        Editing = !Editing;
        EditToggled?.Invoke(this, Editing);
    }

    private void OnPairPhoneClicked(object? sender, EventArgs e) => PairPhoneRequested?.Invoke(this, EventArgs.Empty);

    private static void OnEditingChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is HostTopBar bar)
        {
            var isEditing = (bool)newValue;
            if (isEditing)
            {
                if (Application.Current?.Resources.TryGetValue("PrimaryButton", out var ps) == true && ps is Style primaryStyle)
                    bar.EditBtn.Style = primaryStyle;
                bar.EditBtn.Text = "✓ Done editing";
            }
            else
            {
                if (Application.Current?.Resources.TryGetValue("SecondaryButton", out var ss) == true && ss is Style secondaryStyle)
                    bar.EditBtn.Style = secondaryStyle;
                bar.EditBtn.Text = "✎ Edit";
            }
        }
    }

    private static void OnServerFailureChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is not HostTopBar bar) return;
        var failure = newValue as string;
        var failed = failure is not null;
        if (failed)
            bar.ServerDot.Fill = new SolidColorBrush(Color.FromArgb("#E5484D"));
        else if (Application.Current?.Resources.TryGetValue("Success", out var success) == true && success is Color color)
            bar.ServerDot.Fill = new SolidColorBrush(color);
        bar.CountLabel.IsVisible = !failed;
        bar.ConnectedWord.IsVisible = !failed;
        bar.ServerDownLabel.IsVisible = failed;
        bar.ServerDownLabel.Text = failed ? $"Server not running: {failure}" : string.Empty;
    }

    private async void OnConnectionPillTapped(object? sender, TappedEventArgs e)
    {
        if (ServerFailure is { } failure)
        {
            await Shell.Current.DisplayAlertAsync("Server not running", $"{failure}\n\nPhones cannot connect.", "OK");
            return;
        }

        var addresses = HostAddresses is { Count: > 0 } ? string.Join("\n", HostAddresses) : "None";
        await Shell.Current.DisplayAlertAsync("LAN Endpoints", $"Addresses:\n{addresses}", "OK");
    }
}
