using System.Security.Cryptography;
using System.Text;

namespace Shadows.Net;

/// <summary>
/// Who a player is, wherever they go: a key made once on their computer. There are no accounts, because nobody runs a
/// central server to keep them. A host remembers the public half, and only whoever has the private half can come back as
/// that player.
/// </summary>
public sealed class Identity : IDisposable
{
    private readonly ECDsa _key;

    private Identity(ECDsa key)
    {
        _key = key;
        PublicKey = key.ExportSubjectPublicKeyInfo();
        Key = Convert.ToHexString(SHA256.HashData(PublicKey));
    }

    public byte[] PublicKey { get; }
    /// <summary>A short name for the public half, the same everywhere.</summary>
    public string Key { get; }

    public static Identity New() => new(ECDsa.Create(ECCurve.NamedCurves.nistP256));

    /// <summary>Reads the key kept in a file, or makes one and keeps it there, readable by nobody else.</summary>
    public static Identity Keep(string path)
    {
        if (File.Exists(path))
        {
            var kept = ECDsa.Create();
            try
            {
                kept.ImportFromPem(File.ReadAllText(path));
                return new Identity(kept);
            }
            catch (Exception e) when (e is ArgumentException or CryptographicException)
            {
                kept.Dispose();
                throw new InvalidDataException($"The key in {path} can't be read. It is what proves who you are, so it hasn't been replaced.", e);
            }
        }
        var made = New();
        Secret.Write(path, Encoding.ASCII.GetBytes(made._key.ExportPkcs8PrivateKeyPem()));
        return made;
    }

    public byte[] Sign(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> binding, string name) => _key.SignData(Statement(nonce, binding, name), HashAlgorithmName.SHA256);

    /// <summary>Whose signature this is, or null if it isn't one.</summary>
    public static string? Verify(byte[] publicKey, byte[] signature, ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> binding, string name)
    {
        try
        {
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(publicKey, out _);
            if (key.KeySize != 256 || !key.VerifyData(Statement(nonce, binding, name), signature, HashAlgorithmName.SHA256)) return null;
            // Named after the key as we would write it, so one key can't pass as two by being written oddly.
            return Convert.ToHexString(SHA256.HashData(key.ExportSubjectPublicKeyInfo()));
        }
        catch (CryptographicException) { return null; }
    }

    /// <summary>Shows a password is known without sending it, and in a way that is no use on any other link.</summary>
    public static byte[] ProvePassword(string password, ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> binding) =>
        HMACSHA256.HashData(Encoding.UTF8.GetBytes(password), Statement(nonce, binding, ""));

    public void Dispose() => _key.Dispose();

    private static byte[] Statement(ReadOnlySpan<byte> nonce, ReadOnlySpan<byte> binding, string name) =>
        [.. "Shadows, let me in: "u8, .. SHA256.HashData(nonce), .. SHA256.HashData(binding), .. Encoding.UTF8.GetBytes(name)];
}

/// <summary>Files nobody else on the computer should read.</summary>
internal static class Secret
{
    public static void Write(string path, byte[] bytes)
    {
        if (Path.GetDirectoryName(Path.GetFullPath(path)) is { } folder) Directory.CreateDirectory(folder);
        var how = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) how.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using var to = new FileStream(path, how);
        to.Write(bytes);
    }
}
