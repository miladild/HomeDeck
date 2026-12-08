using HomeDeck.Core.Persistence;

namespace HomeDeck.Core.Tests;

public sealed class JsonFileTests : IDisposable
{
    private readonly TempDirectory _dir = new();

    public void Dispose() => _dir.Dispose();

    public sealed record Sample(string Name, int Count);

    [Fact]
    public void Load_returns_fallback_and_writes_nothing_when_the_file_is_missing()
    {
        var path = _dir.PathTo("sample.json");

        var value = JsonFile.Load(path, () => new Sample("fallback", 7));

        Assert.Equal(new Sample("fallback", 7), value);
        Assert.False(File.Exists(path));
        Assert.Empty(Directory.GetFiles(_dir.Root));
    }

    [Fact]
    public void Save_then_Load_round_trips_the_value()
    {
        var path = _dir.PathTo("sample.json");

        JsonFile.Save(path, new Sample("Desk", 3));
        var loaded = JsonFile.Load(path, () => new Sample("fallback", 0));

        Assert.Equal(new Sample("Desk", 3), loaded);
    }

    [Fact]
    public void Save_writes_indented_pascal_case_json_and_leaves_no_temp_file()
    {
        var path = _dir.PathTo("sample.json");

        JsonFile.Save(path, new Sample("Desk", 3));

        var text = File.ReadAllText(path);
        Assert.Contains("  \"Name\": \"Desk\"", text);
        Assert.False(File.Exists(path + ".tmp"));
        Assert.Single(Directory.GetFiles(_dir.Root));
    }

    [Fact]
    public void Save_replaces_an_existing_file_completely()
    {
        var path = _dir.PathTo("sample.json");
        JsonFile.Save(path, new Sample("A very long first name that is replaced", 1));

        JsonFile.Save(path, new Sample("B", 2));

        Assert.Equal(new Sample("B", 2), JsonFile.Load(path, () => new Sample("fallback", 0)));
    }

    [Fact]
    public void Load_keeps_a_corrupt_copy_and_falls_back_when_content_is_unparseable()
    {
        var path = _dir.PathTo("sample.json");
        File.WriteAllText(path, "{ this is not json");

        var value = JsonFile.Load(path, () => new Sample("fallback", 0));

        Assert.Equal(new Sample("fallback", 0), value);
        var copy = Assert.Single(Directory.GetFiles(_dir.Root, "sample.json.corrupt-*"));
        Assert.Matches(@"^sample\.json\.corrupt-\d{17}$", Path.GetFileName(copy));
        Assert.Equal("{ this is not json", File.ReadAllText(copy));
        Assert.Equal("{ this is not json", File.ReadAllText(path));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("")]
    public void Load_treats_null_or_empty_content_as_corrupt_and_keeps_a_copy(string content)
    {
        var path = _dir.PathTo("sample.json");
        File.WriteAllText(path, content);

        var value = JsonFile.Load(path, () => new Sample("fallback", 0));

        Assert.Equal(new Sample("fallback", 0), value);
        Assert.Single(Directory.GetFiles(_dir.Root, "sample.json.corrupt-*"));
    }

    [Fact]
    public void Load_treats_a_document_that_fails_isValid_as_the_wrong_shape()
    {
        var path = _dir.PathTo("sample.json");
        JsonFile.Save(path, new Sample(string.Empty, -1));

        var value = JsonFile.Load(path, () => new Sample("fallback", 0), sample => sample.Count >= 0 && sample.Name.Length > 0);

        Assert.Equal(new Sample("fallback", 0), value);
        Assert.Single(Directory.GetFiles(_dir.Root, "sample.json.corrupt-*"));
    }

    [Fact]
    public void Save_succeeds_when_another_process_briefly_holds_the_target()
    {
        var path = _dir.PathTo("sample.json");
        JsonFile.Save(path, new Sample("A", 1));
        using var locked = new ManualResetEventSlim();
        var holder = new Thread(() =>
        {
            using var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
            locked.Set();
            Thread.Sleep(100);
        });

        holder.Start();
        locked.Wait();
        JsonFile.Save(path, new Sample("B", 2));
        holder.Join();

        Assert.Equal(new Sample("B", 2), JsonFile.Load(path, () => new Sample("fallback", 0)));
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public void Load_reads_PascalCase_names_case_insensitively()
    {
        var path = _dir.PathTo("sample.json");
        File.WriteAllText(path, "{ \"name\": \"Lower\", \"COUNT\": 5 }");

        var value = JsonFile.Load(path, () => new Sample("fallback", 0));

        Assert.Equal(new Sample("Lower", 5), value);
        Assert.Empty(Directory.GetFiles(_dir.Root, "*.corrupt-*"));
    }
}
