using HomeDeck.Server.Pairing;
using HomeDeck.Shared.Protocol;

namespace HomeDeck.Networking.Tests;

public class PairingServiceTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "homedeck-pairing-" + Guid.NewGuid().ToString("N"));
    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // Best effort: the temp folder is cleared eventually.
        }
        catch (UnauthorizedAccessException)
        {
            // Best effort, as above.
        }
    }

    private PairingService NewService() => new(_directory, _time);

    private static string WrongCodeFor(string code) => code == "000000" ? "111111" : "000000";

    [Fact]
    public void One_code_pairs_one_phone_only()
    {
        var service = NewService();
        var code = service.OpenPairing();

        Assert.NotNull(service.TryPair("phone-a", "Pixel", code));
        Assert.Null(service.TryPair("phone-b", "Galaxy", code));
        Assert.False(service.IsPairingOpen);
        Assert.Equal(new[] { "phone-a" }, service.Devices.Select(d => d.ClientId));
    }

    [Fact]
    public void Fifth_wrong_code_closes_the_window()
    {
        var service = NewService();
        var code = service.OpenPairing();
        var wrong = WrongCodeFor(code);

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            Assert.Null(service.TryPair("phone", "Pixel", wrong));
        }
        Assert.True(service.IsPairingOpen);

        Assert.Null(service.TryPair("phone", "Pixel", wrong));
        Assert.False(service.IsPairingOpen);
        Assert.Null(service.TryPair("phone", "Pixel", code));
    }

    [Fact]
    public void Missing_code_is_not_counted_as_a_wrong_one()
    {
        var service = NewService();
        var code = service.OpenPairing();

        for (var attempt = 0; attempt < 10; attempt++)
        {
            Assert.Null(service.TryPair("phone", "Pixel", null));
        }

        Assert.True(service.IsPairingOpen);
        Assert.NotNull(service.TryPair("phone", "Pixel", code));
    }

    [Fact]
    public void Code_expires_after_two_minutes()
    {
        var service = NewService();
        var code = service.OpenPairing();
        Assert.NotNull(service.PairingExpiresAtUtc);

        _time.Advance(TimeSpan.FromMinutes(2) - TimeSpan.FromSeconds(1));
        Assert.True(service.IsPairingOpen);

        _time.Advance(TimeSpan.FromSeconds(2));
        Assert.False(service.IsPairingOpen);
        Assert.Null(service.PairingExpiresAtUtc);
        Assert.Null(service.TryPair("phone", "Pixel", code));
    }

    [Fact]
    public void Pairing_survives_a_restart()
    {
        var first = NewService();
        var code = first.OpenPairing();
        var token = first.TryPair("phone", "Pixel", code);
        Assert.NotNull(token);

        var second = NewService();

        Assert.Equal(first.ServerId, second.ServerId);
        var device = Assert.Single(second.Devices);
        Assert.Equal("phone", device.ClientId);
        Assert.Equal("Pixel", device.Name);
        const string nonce = "nonce";
        Assert.True(second.VerifyProof("phone", nonce, PairingProof.Compute(token, nonce, "phone")));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("AAAA")]
    [InlineData("not base64 at all!")]
    public void Malformed_proof_is_refused(string? proof)
    {
        var service = NewService();
        service.TryPair("phone", "Pixel", service.OpenPairing());

        Assert.False(service.VerifyProof("phone", "nonce", proof));
    }

    [Fact]
    public void Proof_for_an_unknown_device_is_refused()
    {
        var service = NewService();

        Assert.False(service.VerifyProof("nobody", "nonce", "AAAA"));
        Assert.False(service.VerifyProof("", "nonce", "AAAA"));
    }

    [Fact]
    public void Re_pairing_a_phone_replaces_its_entry_and_token()
    {
        var service = NewService();
        var oldToken = service.TryPair("phone", "Pixel", service.OpenPairing());
        var newToken = service.TryPair("phone", "Pixel", service.OpenPairing());
        Assert.NotNull(oldToken);
        Assert.NotNull(newToken);

        Assert.Single(service.Devices);
        Assert.False(service.VerifyProof("phone", "nonce", PairingProof.Compute(oldToken, "nonce", "phone")));
        Assert.True(service.VerifyProof("phone", "nonce", PairingProof.Compute(newToken, "nonce", "phone")));
    }

    [Fact]
    public void Remove_forgets_the_device_and_raises_DeviceRemoved()
    {
        var service = NewService();
        service.TryPair("phone", "Pixel", service.OpenPairing());
        string? removed = null;
        service.DeviceRemoved += (_, id) => removed = id;

        Assert.True(service.Remove("phone"));
        Assert.False(service.Remove("phone"));

        Assert.Equal("phone", removed);
        Assert.Empty(service.Devices);
    }

    [Fact]
    public void RemoveAll_clears_every_device_and_signals_null()
    {
        var service = NewService();
        service.TryPair("phone-a", "A", service.OpenPairing());
        service.TryPair("phone-b", "B", service.OpenPairing());
        var signals = new List<string?>();
        service.DeviceRemoved += (_, id) => signals.Add(id);

        service.RemoveAll();

        Assert.Empty(service.Devices);
        Assert.Equal(new string?[] { null }, signals);
    }

    [Fact]
    public void Invalid_client_ids_and_long_names_are_handled()
    {
        var service = NewService();
        var code = service.OpenPairing();

        Assert.Null(service.TryPair("", "Pixel", code));
        Assert.Null(service.TryPair(new string('x', 129), "Pixel", code));
        Assert.True(service.IsPairingOpen);

        Assert.NotNull(service.TryPair("phone", new string('n', 100), code));
        Assert.Equal(64, service.Devices.Single().Name.Length);
    }

    [Fact]
    public void Device_evicted_by_the_cap_is_reported_as_removed()
    {
        var service = NewService();
        for (var i = 0; i < 32; i++)
        {
            Assert.NotNull(service.TryPair($"phone-{i}", "P", service.OpenPairing()));
        }
        var removed = new List<string?>();
        service.DeviceRemoved += (_, id) => removed.Add(id);

        Assert.NotNull(service.TryPair("phone-new", "P", service.OpenPairing()));

        Assert.Equal(new string?[] { "phone-0" }, removed);
        Assert.Equal(32, service.Devices.Count);
        Assert.DoesNotContain(service.Devices, d => d.ClientId == "phone-0");
    }
}
