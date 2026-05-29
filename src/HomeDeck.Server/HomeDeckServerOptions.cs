namespace HomeDeck.Server;

public sealed class HomeDeckServerOptions
{
    /// <summary>TCP port to listen on. Default 8910 (chosen because it's unlikely to clash).</summary>
    public int Port { get; set; } = 8910;

    /// <summary>Friendly name advertised to clients in the welcome message.</summary>
    public string ServerName { get; set; } = "HomeDeck";

    /// <summary>Stable id for this server instance; persists across restarts.</summary>
    public string ServerId { get; set; } = Guid.NewGuid().ToString("N");
}
