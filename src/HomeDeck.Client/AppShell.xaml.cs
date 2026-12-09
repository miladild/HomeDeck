namespace HomeDeck.Client;

public partial class AppShell : Shell
{
	private bool _startupTaken;

	public AppShell()
	{
		InitializeComponent();
	}

	/// <summary>True once per window, for the page it starts on.</summary>
	public bool TakeStartup()
	{
		var first = !_startupTaken;
		_startupTaken = true;
		return first;
	}

	// Back closes an open menu before it does anything else.
	protected override bool OnBackButtonPressed()
	{
		if (FlyoutIsPresented)
		{
			FlyoutIsPresented = false;
			return true;
		}

		return base.OnBackButtonPressed();
	}
}
