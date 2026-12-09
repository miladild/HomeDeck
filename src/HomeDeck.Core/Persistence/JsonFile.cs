using System.Globalization;
using System.Text.Json;

namespace HomeDeck.Core.Persistence;

/// <summary>Why <see cref="JsonFile.Load{T}(string, Func{T}, Func{T, bool}, out JsonLoadFailure?)"/> did not use the file.</summary>
/// <param name="Reason">Short technical reason, safe to log.</param>
/// <param name="KeptCopyPath">Full path of the <c>.corrupt-</c> copy that was kept.</param>
public sealed record JsonLoadFailure(string Reason, string KeptCopyPath);

/// <summary>
/// Reads and writes whole JSON documents without destroying the last good copy. Saves go to a temp
/// file that then replaces the target in one move. Content that cannot be used is first kept as a
/// <c>.corrupt-yyyyMMddHHmmssfff</c> copy, so the caller can fall back to defaults safely.
/// </summary>
public static class JsonFile
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    /// <summary>
    /// A missing file returns <paramref name="fallback"/>. Unparseable or <c>null</c> content is kept
    /// as a corrupt copy, and then <paramref name="fallback"/> is returned.
    /// </summary>
    public static T Load<T>(string path, Func<T> fallback) where T : class
        => Load(path, fallback, static _ => true);

    /// <summary>
    /// As <see cref="Load{T}(string, Func{T})"/>, and a document that parses but fails
    /// <paramref name="isValid"/> counts as the wrong shape: corrupt copy, then <paramref name="fallback"/>.
    /// </summary>
    public static T Load<T>(string path, Func<T> fallback, Func<T, bool> isValid) where T : class
        => Load(path, fallback, isValid, out _);

    /// <summary>
    /// As <see cref="Load{T}(string, Func{T}, Func{T, bool})"/>, and <paramref name="failure"/> describes
    /// why the file was not used (null when it was loaded, or was missing). Callers use it to log and warn.
    /// </summary>
    public static T Load<T>(string path, Func<T> fallback, Func<T, bool> isValid, out JsonLoadFailure? failure) where T : class
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(fallback);
        ArgumentNullException.ThrowIfNull(isValid);

        failure = null;
        if (!File.Exists(path))
        {
            return fallback();
        }

        T? value;
        try
        {
            value = JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options);
        }
        catch (JsonException ex)
        {
            failure = new JsonLoadFailure($"the file is not valid JSON: {ex.Message}", KeepUnusableCopy(path));
            return fallback();
        }

        if (value is null || !isValid(value))
        {
            failure = new JsonLoadFailure("the file does not have the expected structure", KeepUnusableCopy(path));
            return fallback();
        }

        return value;
    }

    /// <summary>
    /// Writes <paramref name="value"/> to <c>path.tmp</c>, flushes it to disk, then moves it over
    /// <paramref name="path"/>. A failed save leaves the previous file in place.
    /// </summary>
    public static void Save<T>(string path, T value)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(value);

        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var bytes = JsonSerializer.SerializeToUtf8Bytes(value, Options);
        var temp = fullPath + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }

            MoveWithRetries(temp, fullPath);
        }
        finally
        {
            DeleteLeftOverTemp(temp);
        }
    }

    // Antivirus and indexers can hold the target for a moment. Retry briefly, then let the last error through.
    private static readonly TimeSpan[] MoveRetryDelays =
        [TimeSpan.FromMilliseconds(20), TimeSpan.FromMilliseconds(40), TimeSpan.FromMilliseconds(80), TimeSpan.FromMilliseconds(160)];

    private static void MoveWithRetries(string source, string destination)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                File.Move(source, destination, overwrite: true);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < MoveRetryDelays.Length)
            {
                Thread.Sleep(MoveRetryDelays[attempt]);
            }
        }
    }

    private static string KeepUnusableCopy(string path)
    {
        var stamp = DateTime.Now.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture);
        var copy = $"{path}.corrupt-{stamp}";
        for (var n = 2; File.Exists(copy); n++)
        {
            copy = $"{path}.corrupt-{stamp}-{n}";
        }

        File.Copy(path, copy);
        return copy;
    }

    private static void DeleteLeftOverTemp(string temp)
    {
        try
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort only: the target file is already either the old or the new version.
        }
    }
}
