using Tournee.Models;

namespace Tournee.Services;

public static class DefaultData
{
    public const string Bieres = "Bières";
    public const string BieresSpeciales = "Bières spéciales";
    public const string Softs = "Softs";
    public const string Vins = "Vins";
    public const string Alcools = "Alcools";
    public const string BoissonsChaudes = "Boissons chaudes";
    public const string Autres = "Autres";

    /// <summary>Ancien nom de la sorte <see cref="Alcools"/> (jusqu'à la version 3 des données).</summary>
    public const string LegacyAperitifs = "Apéritifs";

    /// <summary>Sortes proposées, dans l'ordre d'affichage.</summary>
    public static readonly string[] Categories = [Bieres, BieresSpeciales, Softs, Vins, Alcools, BoissonsChaudes];

    public const string FirstVenueName = "Ma carte";

    /// <summary>Modèles de la carte par défaut (jamais modifiés : <see cref="Drinks"/> en renvoie des copies).</summary>
    private static readonly Drink[] Templates =
    [
        new() { Category = Bieres, Name = "Bière", Glass = GlassType.Pinte, Color = Drink.DefaultColor },
        new() { Category = Bieres, Name = "Panaché", Glass = GlassType.Pinte, Color = "#f5d77a" },
        new() { Category = Bieres, Name = "Mazout", Glass = GlassType.Pinte, Color = "#5a2e12" },
        new() { Category = Bieres, Name = "Schuss/Half", Glass = GlassType.Pinte, Color = "#e9a83a" },
        new() { Category = Bieres, Name = "Tango", Glass = GlassType.Pinte, Color = "#d8452e" },

        new() { Category = BieresSpeciales, Name = "Lupulus", Glass = GlassType.Calice, Color = "#f0bd45" },
        new() { Category = BieresSpeciales, Name = "Val-Dieu", Glass = GlassType.Calice, Color = "#d99a2b" },
        new() { Category = BieresSpeciales, Name = "Chouffe", Glass = GlassType.Calice, Color = "#e9b04f" },

        new() { Category = Softs, Name = "Eau plate", Glass = GlassType.Tumbler, Color = "#d6ecf7" },
        new() { Category = Softs, Name = "Eau pétillante", Glass = GlassType.Tumbler, Color = "#a9d8f0" },
        new() { Category = Softs, Name = "Coca", Glass = GlassType.Tumbler, Color = "#4a2516" },
        new() { Category = Softs, Name = "Coca zéro", Glass = GlassType.Tumbler, Color = "#2b1610" },
        new() { Category = Softs, Name = "Limonade", Glass = GlassType.Tumbler, Color = "#f1eec4" },
        new() { Category = Softs, Name = "Jus d'orange", Glass = GlassType.Tumbler, Color = "#f6a21a" },

        new() { Category = Vins, Name = "Vin blanc", Glass = GlassType.Ballon, Color = "#e8d77a" },
        new() { Category = Vins, Name = "Vin rouge", Glass = GlassType.Ballon, Color = "#8e1b3a" },
        new() { Category = Vins, Name = "Vin rosé", Glass = GlassType.Ballon, Color = "#f3a6a0" },

        new() { Category = Alcools, Name = "Jet 27", Glass = GlassType.Tumbler, Color = "#2fbf71" },
        new() { Category = Alcools, Name = "Péket", Glass = GlassType.Shot, Color = "#e9ecd8" },
        new() { Category = Alcools, Name = "Blanc-coca", Glass = GlassType.Tumbler, Color = "#6b3a1f" },
        new() { Category = Alcools, Name = "Blanc-orange", Glass = GlassType.Tumbler, Color = "#f2b347" },

        new() { Category = BoissonsChaudes, Name = "Café", Glass = GlassType.Tasse, Color = "#4b2a17" },
        new() { Category = BoissonsChaudes, Name = "Cappuccino", Glass = GlassType.Tasse, Color = "#c8a27a" },
        new() { Category = BoissonsChaudes, Name = "Thé", Glass = GlassType.Tasse, Color = "#c98a3a" },
        new() { Category = BoissonsChaudes, Name = "Vin chaud", Glass = GlassType.Tasse, Color = "#9b2335" },
    ];

    /// <summary>Boissons rangées dans les Vins jusqu'à la version 3, maintenant dans les Alcools.</summary>
    public static readonly string[] MovedToAlcools = ["Blanc-coca", "Blanc-orange"];

    /// <summary>Sorte de chaque boisson connue (par défaut ou d'anciennes versions), pour les données
    /// enregistrées avant l'ajout des catégories.</summary>
    private static readonly Dictionary<string, string> KnownCategories = new(
        Templates.Select(t => KeyValuePair.Create(t.Name, t.Category))
            .Append(KeyValuePair.Create("Champagne", Vins))
            .Append(KeyValuePair.Create("Cocktail", Alcools))
            .Append(KeyValuePair.Create("Shooter", Alcools)),
        StringComparer.OrdinalIgnoreCase);

    public static AppData Create()
    {
        var venue = new Venue { Name = FirstVenueName, Drinks = Drinks() };
        return new AppData { Venues = [venue], CurrentVenueId = venue.Id };
    }

    /// <summary>La carte par défaut, copiée avec de nouveaux identifiants.</summary>
    public static List<Drink> Drinks() => Templates.Select(NewCopy).ToList();

    /// <summary>Boissons par défaut absentes d'une carte (comparaison des noms sans tenir compte de la casse).</summary>
    public static List<Drink> MissingFrom(IEnumerable<Drink> menu)
    {
        var names = menu.Select(d => d.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Templates.Where(t => !names.Contains(t.Name)).Select(NewCopy).ToList();
    }

    public static string GuessCategory(string name) =>
        KnownCategories.GetValueOrDefault(name.Trim(), Autres);

    private static Drink NewCopy(Drink template)
    {
        var copy = template.Clone();
        copy.Id = Guid.NewGuid();
        return copy;
    }
}
