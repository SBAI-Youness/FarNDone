using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace FarNDone.Server.Security;

/// <summary>
/// A phone the PC owner allowed. We keep only the HASH of its token, never the token itself.
/// </summary>
public sealed record TrustedDevice(string Name, string TokenHash, DateTimeOffset PairedAt);

/// <summary>
/// The list of trusted phones, saved in a JSON file (trusted_devices.json).
///
/// How tokens work:
/// 1. When the owner clicks Allow, we create a long random token and give it to the phone ONCE.
/// 2. We save only SHA-256(token). A hash cannot be turned back into the token.
/// 3. When the phone reconnects, it sends its token; we hash it and look for that hash.
/// So someone who steals the file still cannot connect: they have hashes, not tokens.
/// </summary>
public sealed class DeviceRegistry
{
    // Readable file, with names like "tokenHash" (camelCase) as usual in JSON
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly string _filePath;
    private readonly TimeProvider _time;
    private readonly Lock _lock = new();
    private readonly List<TrustedDevice> _devices;

    public DeviceRegistry(string filePath, TimeProvider time)
    {
        _filePath = Path.GetFullPath(filePath);
        _time = time;
        _devices = Load(_filePath);
    }

    /// <summary>A copy of the list, for the PC window. Changing the copy changes nothing here.</summary>
    public IReadOnlyList<TrustedDevice> Devices
    {
        get { lock (_lock) { return _devices.ToList(); } }
    }

    /// <summary>
    /// Trusts a new phone and returns its token. This is the only moment the token exists
    /// in clear on the PC: it is sent to the phone and then forgotten.
    /// </summary>
    public string AddDevice(string name)
    {
        // 32 random bytes = 256 bits: impossible to guess. As hex text it is 64 characters.
        string token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

        lock (_lock)
        {
            _devices.Add(new TrustedDevice(name, Hash(token), _time.GetUtcNow()));
            Save();
        }
        return token;
    }

    /// <summary>Finds the phone that owns this token, or null if the token is unknown.</summary>
    public TrustedDevice? FindByToken(string token)
    {
        string hash = Hash(token);
        lock (_lock)
        {
            return _devices.FirstOrDefault(device => device.TokenHash == hash);
        }
    }

    /// <summary>Forgets a phone: its token stops working. Returns false if it was not in the list.</summary>
    public bool Remove(TrustedDevice device)
    {
        lock (_lock)
        {
            bool removed = _devices.Remove(device);
            if (removed)
            {
                Save();
            }
            return removed;
        }
    }

    private static string Hash(string token)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexStringLower(hash);
    }

    private static List<TrustedDevice> Load(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return [];
        }

        try
        {
            List<TrustedDevice> devices = JsonSerializer.Deserialize<List<TrustedDevice>>(File.ReadAllText(filePath), JsonOptions) ?? [];
            // An entry without a name or a hash (old format, file edited by hand) is useless: skip it
            return devices
                .Where(device => device is not null && !string.IsNullOrEmpty(device.Name) && !string.IsNullOrEmpty(device.TokenHash))
                .ToList();
        }
        catch (JsonException)
        {
            // A broken file must not stop the app: we start with an empty list
            // and the phones simply pair again
            return [];
        }
    }

    // Always called inside the lock
    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);

        // Write to a temporary file first, then replace the real one in one move.
        // If the PC shuts down in the middle, the old file is still complete.
        string tempPath = _filePath + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(_devices, JsonOptions));
        File.Move(tempPath, _filePath, overwrite: true);
    }
}