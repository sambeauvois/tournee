using System.Buffers.Text;
using System.IO.Compression;

namespace Tournee.Services;

/// <summary>Outils communs aux liens de partage (commande, carte). Le contenu est placé après le « # »
/// de l'adresse : il n'est jamais envoyé au serveur qui héberge l'app.</summary>
public static class ShareLink
{
    /// <summary>Taille maximale d'un contenu décompressé (protège contre un lien piégé).</summary>
    private const int MaxDecodedBytes = 64 * 1024;

    /// <summary>Le code qui suit <paramref name="prefix"/> dans l'adresse, ou null s'il n'y en a pas.</summary>
    public static string? CodeFrom(string uri, string prefix)
    {
        var index = uri.IndexOf(prefix, StringComparison.Ordinal);
        return index < 0 ? null : uri[(index + prefix.Length)..];
    }

    /// <summary>Compresse puis encode en base64 « URL » (lien et QR code plus courts).</summary>
    public static string Compress(byte[] data)
    {
        using var output = new MemoryStream();
        using (var deflate = new DeflateStream(output, CompressionLevel.SmallestSize))
            deflate.Write(data);
        return Base64Url.EncodeToString(output.ToArray());
    }

    /// <summary>Inverse de <see cref="Compress"/>. Lève <see cref="FormatException"/> ou
    /// <see cref="InvalidDataException"/> si le code est abîmé.</summary>
    public static byte[] Decompress(string code)
    {
        using var deflate = new DeflateStream(new MemoryStream(Base64Url.DecodeFromChars(code)), CompressionMode.Decompress);
        using var output = new MemoryStream();
        var buffer = new byte[4096];
        int read;
        while ((read = deflate.Read(buffer)) > 0)
        {
            if (output.Length + read > MaxDecodedBytes) throw new InvalidDataException("Contenu trop volumineux.");
            output.Write(buffer, 0, read);
        }
        return output.ToArray();
    }

    public static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
