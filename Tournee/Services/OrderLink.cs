using System.Buffers.Text;
using System.Text;
using System.Text.Json;
using Tournee.Models;

namespace Tournee.Services;

/// <summary>Transforme une commande en lien (et inversement). La commande est placée après le « # »
/// de l'adresse : elle n'est jamais envoyée au serveur qui héberge l'app.</summary>
public static class OrderLink
{
    public const string FragmentPrefix = "#commande=";
    private const int MaxLines = 60;
    private const int MaxQuantity = 99;
    private const int MaxNameLength = 40;

    public static string Build(string baseUri, SharedOrder order) =>
        baseUri + FragmentPrefix + Encode(order);

    public static string Encode(SharedOrder order) =>
        Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(order, AppJsonContext.Default.SharedOrder));

    /// <summary>Lit la commande contenue dans une adresse, ou renvoie null si l'adresse n'en contient pas
    /// (ou une commande invalide).</summary>
    public static SharedOrder? TryRead(string uri)
    {
        var index = uri.IndexOf(FragmentPrefix, StringComparison.Ordinal);
        if (index < 0) return null;
        var code = uri[(index + FragmentPrefix.Length)..];

        try
        {
            var order = JsonSerializer.Deserialize(Base64Url.DecodeFromChars(code), AppJsonContext.Default.SharedOrder);
            return Sanitize(order);
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            return null;
        }
    }

    private static SharedOrder? Sanitize(SharedOrder? order)
    {
        if (order?.Lines is null) return null;

        var lines = order.Lines
            .Where(l => !string.IsNullOrWhiteSpace(l.Name) && l.Quantity > 0)
            .Take(MaxLines)
            .Select(l => new SharedLine
            {
                Name = Truncate(l.Name.Trim(), MaxNameLength),
                Quantity = Math.Min(l.Quantity, MaxQuantity),
                Category = string.IsNullOrWhiteSpace(l.Category) ? null : Truncate(l.Category.Trim(), 24),
                Glass = l.Glass is { } g && Enum.IsDefined(g) ? g : null
            })
            .ToList();

        if (lines.Count == 0) return null;
        var payer = string.IsNullOrWhiteSpace(order.Payer) ? null : Truncate(order.Payer.Trim(), 24);
        return new SharedOrder { Payer = payer, Lines = lines };
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

    /// <summary>Texte lisible de la commande (pour un SMS, WhatsApp…).</summary>
    public static string ToText(SharedOrder order, decimal? total = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine(order.Payer is null ? "Tournée :" : $"Tournée de {order.Payer} :");
        foreach (var line in order.Lines) sb.AppendLine($"{line.Quantity} × {line.Name}");
        if (total is decimal t) sb.AppendLine($"Total : {Format.Euro(t)}");
        return sb.ToString().TrimEnd();
    }
}
