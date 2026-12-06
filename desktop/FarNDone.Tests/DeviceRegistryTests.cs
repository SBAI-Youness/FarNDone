using FarNDone.Core.Protocol;
using FarNDone.Server.Security;

namespace FarNDone.Tests;

/// <summary>
/// Each test gets its own empty temporary folder, deleted at the end (Dispose),
/// so tests never touch the real trusted_devices.json or each other's files.
/// </summary>
public class DeviceRegistryTests : IDisposable
{
    private readonly FakeTime _time = new();
    private readonly string _folder = Directory.CreateTempSubdirectory("farndone-tests-").FullName;
    private readonly string _filePath;

    public DeviceRegistryTests()
    {
        _filePath = Path.Combine(_folder, "trusted_devices.json");
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void AddDevice_GivesALongRandomToken()
    {
        string token = NewRegistry().AddDevice("Pixel 7");

        // 32 bytes written as hex = 64 characters 0-9 a-f
        Assert.Matches("^[0-9a-f]{64}$", token);
    }

    [Fact]
    public void Token_IsAcceptedByTheProtocolParser()
    {
        // The token the PC creates must pass the phone-message checks of step 1
        string token = NewRegistry().AddDevice("Pixel 7");

        var result = MessageParser.Parse($$"""{"v":1,"t":"auth","token":"{{token}}","device":"Pixel 7"}""");
        Assert.True(result.IsValid, result.Error);
    }

    [Fact]
    public void TwoDevices_GetDifferentTokens()
    {
        var registry = NewRegistry();
        Assert.NotEqual(registry.AddDevice("Pixel 7"), registry.AddDevice("Galaxy S23"));
    }

    [Fact]
    public void FindByToken_FindsTheRightDevice()
    {
        var registry = NewRegistry();
        string pixelToken = registry.AddDevice("Pixel 7");
        registry.AddDevice("Galaxy S23");

        TrustedDevice? device = registry.FindByToken(pixelToken);

        Assert.NotNull(device);
        Assert.Equal("Pixel 7", device.Name);
        Assert.Equal(_time.GetUtcNow(), device.PairedAt);
    }

    [Fact]
    public void UnknownToken_IsNotFound()
    {
        var registry = NewRegistry();
        registry.AddDevice("Pixel 7");

        Assert.Null(registry.FindByToken(new string('a', 64)));
    }

    [Fact]
    public void File_ContainsTheHash_NeverTheToken()
    {
        string token = NewRegistry().AddDevice("Pixel 7");

        string file = File.ReadAllText(_filePath);
        Assert.DoesNotContain(token, file);
        Assert.Contains("tokenHash", file);
    }

    [Fact]
    public void Devices_AreStillThereAfterARestart()
    {
        string token = NewRegistry().AddDevice("Pixel 7");

        // A new registry reading the same file = the app was closed and opened again
        var afterRestart = NewRegistry();

        Assert.Equal("Pixel 7", afterRestart.FindByToken(token)?.Name);
        Assert.Single(afterRestart.Devices);
    }

    [Fact]
    public void RemovedDevice_CannotConnectAnymore_EvenAfterARestart()
    {
        var registry = NewRegistry();
        string token = registry.AddDevice("Pixel 7");

        Assert.True(registry.Remove(registry.FindByToken(token)!));

        Assert.Null(registry.FindByToken(token));
        Assert.Null(NewRegistry().FindByToken(token));
    }

    [Fact]
    public void Remove_UnknownDevice_ReturnsFalse()
    {
        var device = new TrustedDevice("Ghost", "abc", _time.GetUtcNow());
        Assert.False(NewRegistry().Remove(device));
    }

    [Fact]
    public void Devices_IsACopy()
    {
        var registry = NewRegistry();
        registry.AddDevice("Pixel 7");

        var copy = (List<TrustedDevice>)registry.Devices;
        copy.Clear();

        Assert.Single(registry.Devices);
    }

    [Fact]
    public void BrokenFile_StartsWithAnEmptyList()
    {
        File.WriteAllText(_filePath, "this is not JSON {{{");

        Assert.Empty(NewRegistry().Devices);
    }

    [Fact]
    public void IncompleteEntries_AreSkipped()
    {
        // An old file format, a null, and one good entry
        File.WriteAllText(_filePath, """
            [
              { "deviceName": "Old format", "token": "abc" },
              null,
              { "name": "", "tokenHash": "abc", "pairedAt": "2026-01-01T12:00:00+00:00" },
              { "name": "Pixel 7", "tokenHash": "abc", "pairedAt": "2026-01-01T12:00:00+00:00" }
            ]
            """);

        Assert.Equal("Pixel 7", Assert.Single(NewRegistry().Devices).Name);
    }

    [Fact]
    public void MissingFolder_IsCreated()
    {
        string deepPath = Path.Combine(_folder, "a", "b", "trusted_devices.json");
        new DeviceRegistry(deepPath, _time).AddDevice("Pixel 7");

        Assert.True(File.Exists(deepPath));
    }

    private DeviceRegistry NewRegistry() => new(_filePath, _time);
}
