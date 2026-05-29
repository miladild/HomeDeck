namespace HomeDeck.Core.Actions;

public sealed record ActionResult(bool Success, string? Message = null)
{
    public static ActionResult Ok() => new(true);
    public static ActionResult Ok(string message) => new(true, message);
    public static ActionResult Fail(string message) => new(false, message);
}
