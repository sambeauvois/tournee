using System.Text.Json.Serialization;

namespace Tournee.Models;

/// <summary>Forme de verre utilisée pour dessiner l'icône d'une boisson.</summary>
public enum GlassType { Pinte, Calice, Ballon, Flute, Cocktail, Tumbler, Tasse, Shot }

public static class GlassTypeExtensions
{
    public static string Label(this GlassType glass) => glass switch
    {
        GlassType.Pinte => "Pinte",
        GlassType.Calice => "Calice",
        GlassType.Ballon => "Vin",
        GlassType.Flute => "Flûte",
        GlassType.Cocktail => "Cocktail",
        GlassType.Tumbler => "Verre droit",
        GlassType.Tasse => "Tasse",
        GlassType.Shot => "Shooter",
        _ => glass.ToString()
    };
}

public class Drink
{
    /// <summary>Couleur de la bière, aussi utilisée pour l'icône de l'app.</summary>
    public const string DefaultColor = "#f2b632";

    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    /// <summary>Sorte de boisson (Bières, Softs, Vins…) : sert à grouper la carte.</summary>
    public string Category { get; set; } = "";
    public GlassType Glass { get; set; } = GlassType.Pinte;
    /// <summary>Couleur du liquide dans l'icône (format #rrggbb).</summary>
    public string Color { get; set; } = DefaultColor;
    public decimal? Price { get; set; }

    /// <summary>Copie (même identifiant). Toutes les propriétés sont des valeurs : une copie superficielle suffit.</summary>
    public Drink Clone() => (Drink)MemberwiseClone();

    public bool HasName(string name) => string.Equals(Name, name, StringComparison.OrdinalIgnoreCase);
}

public class Friend
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    /// <summary>Présent ce soir : seuls les amis présents peuvent être désignés pour payer.</summary>
    public bool IsHere { get; set; } = true;
}

/// <summary>Ligne d'une tournée enregistrée. Nom, verre et prix sont copiés pour que
/// l'historique reste lisible même si la boisson est modifiée ou supprimée de la carte.</summary>
public class RoundLine
{
    public Guid DrinkId { get; set; }
    public string DrinkName { get; set; } = "";
    public GlassType Glass { get; set; }
    public string Color { get; set; } = Drink.DefaultColor;
    public int Quantity { get; set; }
    public decimal? UnitPrice { get; set; }
}

public class Round
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime Date { get; set; }
    public Guid? PayerId { get; set; }
    public string? PayerName { get; set; }
    /// <summary>Lieu où la tournée a été payée.</summary>
    public string? VenueName { get; set; }
    public List<RoundLine> Lines { get; set; } = [];

    [JsonIgnore]
    public int GlassCount => Lines.Sum(l => l.Quantity);

    /// <summary>Total si au moins une boisson a un prix, sinon null.</summary>
    [JsonIgnore]
    public decimal? Total => Lines.Any(l => l.UnitPrice.HasValue)
        ? Lines.Sum(l => (l.UnitPrice ?? 0) * l.Quantity)
        : null;

    [JsonIgnore]
    public bool HasMissingPrices => Lines.Any(l => !l.UnitPrice.HasValue);
}

/// <summary>Un lieu (buvette du foot, café du coin…) avec sa propre carte, ses prix et sa tournée en cours.</summary>
public class Venue
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public List<Drink> Drinks { get; set; } = [];
    /// <summary>Tournée en cours dans ce lieu : identifiant de boisson → quantité.</summary>
    public Dictionary<Guid, int> Current { get; set; } = [];
}

/// <summary>Tout ce que l'app enregistre sur le téléphone.</summary>
public class AppData
{
    public const int CurrentVersion = 6;

    /// <summary>Version du format : 1 = une seule carte, 2 = une carte par lieu,
    /// 3 = tournée en cours rangée dans chaque lieu, 4 = sorte « Apéritifs » renommée « Alcools »,
    /// 5 = Blanc-coca et Blanc-orange en verre droit, 6 = Café des Softs vers les Boissons chaudes.</summary>
    public int Version { get; set; } = CurrentVersion;
    /// <summary>Les cartes, une par lieu. Il y en a toujours au moins une.</summary>
    public List<Venue> Venues { get; set; } = [];
    public Guid CurrentVenueId { get; set; }
    public List<Friend> Friends { get; set; } = [];
    /// <summary>Tournées payées, la plus récente en premier.</summary>
    public List<Round> History { get; set; } = [];
    /// <summary>Payeur choisi à la main pour la tournée en cours (null = suggestion automatique).</summary>
    public Guid? CurrentPayerId { get; set; }

    /// <summary>Anciens formats : carte unique (v1) et tournée en cours globale (v1-2). Lues au chargement
    /// puis déplacées dans les lieux.</summary>
    public List<Drink>? Drinks { get; set; }
    public Dictionary<Guid, int>? Current { get; set; }
}

/// <summary>Commande envoyée à un autre téléphone (lien ou QR code). Noms courts pour garder le QR code lisible.</summary>
public class SharedOrder
{
    /// <summary>Qui paie (prénom), si connu.</summary>
    [JsonPropertyName("p")] public string? Payer { get; set; }
    [JsonPropertyName("l")] public List<SharedLine> Lines { get; set; } = [];
}

public class SharedLine
{
    [JsonPropertyName("n")] public string Name { get; set; } = "";
    [JsonPropertyName("q")] public int Quantity { get; set; }
    /// <summary>Sorte et verre : servent à créer la boisson si elle n'est pas sur la carte du destinataire.</summary>
    [JsonPropertyName("c")] public string? Category { get; set; }
    [JsonPropertyName("g")] public GlassType? Glass { get; set; }
}

/// <summary>Carte d'un lieu envoyée à un autre utilisateur (lien ou QR code, compressé).</summary>
public class SharedMenu
{
    [JsonPropertyName("n")] public string Name { get; set; } = "";
    [JsonPropertyName("d")] public List<SharedMenuDrink> Drinks { get; set; } = [];
}

public class SharedMenuDrink
{
    [JsonPropertyName("n")] public string Name { get; set; } = "";
    [JsonPropertyName("c")] public string? Category { get; set; }
    [JsonPropertyName("g")] public GlassType? Glass { get; set; }
    [JsonPropertyName("k")] public string? Color { get; set; }
    [JsonPropertyName("p")] public decimal? Price { get; set; }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(AppData))]
[JsonSerializable(typeof(SharedOrder))]
[JsonSerializable(typeof(SharedMenu))]
internal partial class AppJsonContext : JsonSerializerContext;
