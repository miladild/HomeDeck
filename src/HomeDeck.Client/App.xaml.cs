using HomeDeck.Core.Client;

namespace HomeDeck.Client;

public partial class App : Application
{
	private readonly IHomeDeckClientConnection _connection;

	public App(IHomeDeckClientConnection connection)
	{
		_connection = connection;
		InitializeComponent();
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		var window = new Window(new AppShell());
		window.Stopped += async (_, _) => await _connection.SuspendAsync();
		window.Resumed += (_, _) => _connection.Resume();
		// A recreated activity can raise Activated without Resumed. Resume() returns at once when there is no session.
		window.Activated += (_, _) => _connection.Resume();
		return window;
	}
}
