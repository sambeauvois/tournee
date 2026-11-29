using System.Text.Json;
using System.Text.RegularExpressions;
using Tournee.Models;

namespace Tournee.Services;

/// <summary>Transforme la carte d'un lieu en lien (et inversement), pour l'envoyer à un autre utilisateur.</summary>
public static partial class MenuLink
{
    public const string FragmentPrefix = "#carte=";
    private const int MaxDrinks = 100;
    private const int MaxNameLength = 40;
    private const int MaxVenueNameLength = 30;
    private const int MaxCategoryLength = 24;

    public static string Build(string baseUri, SharedMenu menu) =>
        baseUri + FragmentPrefix + ShareLink.Compress(JsonSerializer.SerializeToUtf8Bytes(menu, AppJsonContext.Default.SharedMenu));

    /// <summary>Lit la carte contenue dans une adresse, ou renvoie null si elle est absente ou invalide.</summary>
    public static SharedMenu? TryRead(string uri)
    {
        if (ShareLink.CodeFrom(uri, FragmentPrefix) is not { } code) return null;
        try
        {
            return Sanitize(JsonSerializer.Deserialize(ShareLink.Decompress(code), AppJsonContext.Default.SharedMenu));
        }
        catch (Exception ex) when (ex is FormatException or InvalidDataException or JsonException)
        {
            return null;
        }
    }

    /// <summary>Message accompagnant le lien (SMS, WhatsApp…).</summary>
    public static string ToText(SharedMenu menu) =>
        $"Carte « {menu.Name} » ({Format.Plural(menu.Drinks.Count, "boisson", "boissons")}) pour C'est ma tournée.\n\nL'ajouter dans l'app :";

    private static SharedMenu? Sanitize(SharedMenu? menu)
    {
        if (menu?.Drinks is null) return null;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var drinks = new List<SharedMenuDrink>();
        foreach (var d in menu.Drinks)
        {
            if (string.IsNullOrWhiteSpace(d.Name)) continue;
            var name = ShareLink.Truncate(d.Name.Trim(), MaxNameLength);
            if (!seen.Add(name)) continue;
            drinks.Add(new SharedMenuDrink
            {
                Name = name,
                Category = string.IsNullOrWhiteSpace(d.Category) ? DefaultData.Autres : ShareLink.Truncate(d.Category.Trim(), MaxCategoryLength),
                Glass = d.Glass is { } g && Enum.IsDefined(g) ? g : GlassType.Tumbler,
                Color = d.Color is { } c && ColorPattern().IsMatch(c) ? c : Drink.DefaultColor,
                Price = d.Price is decimal p && p >= 0 && p <= 9999 ? Math.Round(p, 2) : null
            });
            if (drinks.Count == MaxDrinks) break;
        }

        if (drinks.Count == 0) return null;
        var venueName = string.IsNullOrWhiteSpace(menu.Name) ? "Carte reçue" : ShareLink.Truncate(menu.Name.Trim(), MaxVenueNameLength);
        return new SharedMenu { Name = venueName, Drinks = drinks };
    }

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex ColorPattern();
}
