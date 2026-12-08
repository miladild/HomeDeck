using SharedPage = HomeDeck.Shared.Models.Page;
using HomeDeck.Shared.Models;

namespace HomeDeck.Host.Controls;

public partial class PagesRail : ContentView
{
    public static readonly BindableProperty PagesProperty =
        BindableProperty.Create(nameof(Pages), typeof(IEnumerable<SharedPage>), typeof(PagesRail), default(IEnumerable<SharedPage>));

    public static readonly BindableProperty ActivePageProperty =
        BindableProperty.Create(nameof(ActivePage), typeof(SharedPage), typeof(PagesRail), default(SharedPage), BindingMode.TwoWay);

    public static readonly BindableProperty EditingProperty =
        BindableProperty.Create(nameof(Editing), typeof(bool), typeof(PagesRail), false);

    public static readonly BindableProperty ProfileProperty =
        BindableProperty.Create(nameof(Profile), typeof(Profile), typeof(PagesRail), default(Profile));

    public static readonly BindableProperty ProfilesProperty =
        BindableProperty.Create(nameof(Profiles), typeof(IEnumerable<Profile>), typeof(PagesRail), default(IEnumerable<Profile>));

    public IEnumerable<SharedPage> Pages
    {
        get => (IEnumerable<SharedPage>)GetValue(PagesProperty);
        set => SetValue(PagesProperty, value);
    }

    public SharedPage ActivePage
    {
        get => (SharedPage)GetValue(ActivePageProperty);
        set => SetValue(ActivePageProperty, value);
    }

    public bool Editing
    {
        get => (bool)GetValue(EditingProperty);
        set => SetValue(EditingProperty, value);
    }

    public Profile Profile
    {
        get => (Profile)GetValue(ProfileProperty);
        set => SetValue(ProfileProperty, value);
    }

    public IEnumerable<Profile> Profiles
    {
        get => (IEnumerable<Profile>)GetValue(ProfilesProperty);
        set => SetValue(ProfilesProperty, value);
    }

    public event EventHandler? AddPageRequested;
    public event EventHandler? SetupsRequested;

    public PagesRail() => InitializeComponent();

    private void OnAddPageClicked(object? sender, EventArgs e) => AddPageRequested?.Invoke(this, EventArgs.Empty);

    private void OnSetupsClicked(object? sender, EventArgs e) => SetupsRequested?.Invoke(this, EventArgs.Empty);

    private void OnPageRowTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject bo && bo.BindingContext is SharedPage page)
        {
            ActivePage = page;
        }
    }

    private async void OnProfileTapped(object? sender, TappedEventArgs e)
    {
        if (Profiles is null || !Profiles.Any()) return;
        var names = Profiles.Select(p => p.Name).ToArray();
        var result = await Shell.Current.DisplayActionSheetAsync("Select Profile", "Cancel", null, names);
        if (result != "Cancel" && !string.IsNullOrWhiteSpace(result))
        {
            // Set current profile
        }
    }
}
