using HomeDeck.Shared.Models;

namespace HomeDeck.Host.Controls;

public partial class HostTopBar : ContentView
{
    public static readonly BindableProperty EditingProperty =
        BindableProperty.Create(nameof(Editing), typeof(bool), typeof(HostTopBar), false, BindingMode.TwoWay, propertyChanged: OnEditingChanged);

    public static readonly BindableProperty ConnectedCountProperty =
        BindableProperty.Create(nameof(ConnectedCount), typeof(int), typeof(HostTopBar), 0);

    public static readonly BindableProperty HostAddressesProperty =
        BindableProperty.Create(nameof(HostAddresses), typeof(IList<string>), typeof(HostTopBar), default(IList<string>));

    public static readonly BindableProperty ClientsProperty =
        BindableProperty.Create(nameof(Clients), typeof(IList<ClientInfo>), typeof(HostTopBar), default(IList<ClientInfo>));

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

    public IList<string> HostAddresses
    {
        get => (IList<string>)GetValue(HostAddressesProperty);
        set => SetValue(HostAddressesProperty, value);
    }

    public IList<ClientInfo> Clients
    {
        get => (IList<ClientInfo>)GetValue(ClientsProperty);
        set => SetValue(ClientsProperty, value);
    }

    public event EventHandler<bool>? EditToggled;

    public HostTopBar() => InitializeComponent();

    private void OnEditToggleClicked(object? sender, EventArgs e)
    {
        Editing = !Editing;
        EditToggled?.Invoke(this, Editing);
    }

    private static void OnEditingChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is HostTopBar bar)
        {
            var isEditing = (bool)newValue;
            if (isEditing)
            {
                bar.EditBtn.Style = (Style)Application.Current!.Resources["PrimaryButton"];
                bar.EditBtn.Text = "✓ Done editing";
            }
            else
            {
                bar.EditBtn.Style = (Style)Application.Current!.Resources["SecondaryButton"];
                bar.EditBtn.Text = "✎ Edit";
            }
        }
    }

    private async void OnConnectionPillTapped(object? sender, TappedEventArgs e)
    {
        var addresses = HostAddresses is not null ? string.Join("\n", HostAddresses) : "None";
        await Shell.Current.DisplayAlert("LAN Endpoints", $"Addresses:\n{addresses}", "OK");
    }
}
