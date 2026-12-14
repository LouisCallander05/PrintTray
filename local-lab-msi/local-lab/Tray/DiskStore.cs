using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
namespace SchoolPrint;

internal sealed class DiskStore(string directory) : IStateStore
{
    private const int Max = 4 * 1024 * 1024;
    private string PathName => Path.Combine(directory, "owned-v1.json");
    private sealed record Envelope(int Schema, byte[] Payload, byte[] Sha256);
    private static readonly JsonSerializerOptions Options = new() {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, AllowDuplicateProperties = false,
        RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true, MaxDepth = 24 };

    public State Load()
    {
        // Never treat a failed access check or an unreadable directory as an empty inventory.
        Directory.CreateDirectory(directory);
        FileStream stream;
        try { stream = new FileStream(PathName, FileMode.Open, FileAccess.Read, FileShare.Read); }
        catch (FileNotFoundException) { return new State(); }
        using (stream) {
            if (stream.Length is < 1 or > Max) throw new InvalidDataException("Ownership file length invalid; sync blocked.");
            var bytes = new byte[(int)stream.Length]; stream.ReadExactly(bytes);
            try {
                var env = JsonSerializer.Deserialize<Envelope>(bytes, Options);
                if (env is null || env.Schema != 1 || env.Payload is null || env.Sha256 is null ||
                    !CryptographicOperations.FixedTimeEquals(SHA256.HashData(env.Payload), env.Sha256))
                    throw new InvalidDataException("Ownership file checksum or schema invalid; sync blocked.");
                using var doc = JsonDocument.Parse(env.Payload);
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(nameof(State.Policies), out var policies) ||
                    policies.ValueKind != JsonValueKind.Object || !root.TryGetProperty(nameof(State.Owned), out var owned) || owned.ValueKind != JsonValueKind.Object)
                    throw new InvalidDataException("Ownership payload is incomplete; sync blocked.");
                return JsonSerializer.Deserialize<State>(env.Payload, Options) ?? throw new JsonException("Empty ownership data.");
            } catch (JsonException ex) { throw new InvalidDataException("Invalid ownership file; sync blocked. Preserve the file for review.", ex); }
        }
    }

    public void Save(State state)
    {
        Directory.CreateDirectory(directory);
        var data = JsonSerializer.SerializeToUtf8Bytes(state, Options);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new Envelope(1, data, SHA256.HashData(data)), Options);
        if (bytes.Length > Max) throw new InvalidDataException("Ownership file exceeds safety limit.");
        var tmp = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
        try {
            using (var stream = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                stream.Write(bytes); stream.Flush(flushToDisk: true);
            }
            File.Move(tmp, PathName, overwrite:true); // rename on same volume, no delete-then-write window
        } finally { File.Delete(tmp); }
    }
}
