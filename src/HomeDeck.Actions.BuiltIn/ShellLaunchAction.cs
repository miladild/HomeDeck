using System.Diagnostics;
using HomeDeck.Core.Actions;

namespace HomeDeck.Actions.BuiltIn;

/// <summary>
/// Launches an executable or opens a file/URL via the OS shell.
/// Parameters: <c>path</c> (required), <c>args</c> (optional).
/// </summary>
[HomeDeckAction("homedeck.shell.launch", "Launch / open", Category = "System")]
public sealed class ShellLaunchAction : IAction
{
    public string Id => "homedeck.shell.launch";
    public string DisplayName => "Launch / open";
    public string? Category => "System";

    public Task<ActionResult> ExecuteAsync(ActionContext context, CancellationToken cancellationToken)
    {
        var path = context.GetRequiredParameter("path");
        var args = context.GetParameter("args") ?? string.Empty;

        var psi = new ProcessStartInfo
        {
            FileName = path,
            Arguments = args,
            UseShellExecute = true,
        };
        Process.Start(psi);
        return Task.FromResult(ActionResult.Ok($"Launched {path}"));
    }
}
