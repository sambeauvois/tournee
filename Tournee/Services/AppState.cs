using System.Text.Json;
using Microsoft.JSInterop;
using Tournee.Models;

namespace Tournee.Services;

/// <summary>État de l'app, gardé en mémoire et enregistré dans le localStorage du téléphone
/// après chaque modification. Aucune donnée ne quitte l'appareil.</summary>
/// <remarks>Le localStorage est appelé de façon synchrone (possible en WebAssembly) : un appui sur une
/// boisson ne provoque qu'un seul rendu.</remarks>
public sealed class AppState(IJSRuntime js)
{
    private const string StorageKey = "tournee.data.v1";
    private readonly IJSInProcessRuntime jsSync = (IJSInProcessRuntime)js;

    public AppData Data { get; private set; } = new();
    public bool IsLoaded { get; private set; }

    /// <summary>Déclenché après chaque modification enregistrée.</summary>
    public event Action? Changed;

    // Valeurs dérivées, calculées au plus une fois entre deux modifications.
    private Round? currentRound;
    private Dictionary<Guid, PayerStats>? payerStats;

    public readonly record struct PayerStats(int Rounds, decimal Spent, DateTime LastPaid);

    // ---------- Chargement / enregistrement ----------

    public void Load()
    {
        if (IsLoaded) return;

        var json = jsSync.Invoke<string?>("localStorage.getItem", StorageKey);
        try
        {
            Data = Normalize(string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize(json, AppJsonContext.Default.AppData));
        }
        catch (JsonException)
        {
            // On garde une copie des données illisibles plutôt que de les perdre.
            jsSync.InvokeVoid("localStorage.setItem", $"{StorageKey}.illisible.{DateTime.Now:yyyyMMddHHmmss}", json);
            Data = DefaultData.Create();
        }

        IsLoaded = true;
        Save(); // enregistre les données par défaut ou migrées
    }

    private void Save()
    {
        currentRound = null;
        payerStats = null;
        jsSync.InvokeVoid("localStorage.setItem", StorageKey, Export());
        Changed?.Invoke();
    }

    /// <summary>Répare les données lues et convertit les anciens formats.</summary>
    private static AppData Normalize(AppData? data)
    {
        if (data is null) return DefaultData.Create();
        data.Venues ??= [];
        data.Friends ??= [];
        data.History ??= [];
        foreach (var round in data.History) round.Lines ??= [];

        if (data.Version < 2)
        {
            // Une seule carte, parfois sans catégories → elle devient le premier lieu.
            var drinks = data.Drinks ?? DefaultData.Drinks();
            foreach (var drink in drinks.Where(d => string.IsNullOrWhiteSpace(d.Category)))
                drink.Category = DefaultData.GuessCategory(drink.Name);
            data.Venues.Add(new Venue { Name = DefaultData.FirstVenueName, Drinks = drinks });
        }

        if (data.Version < 3)
        {
            // Tournée en cours globale → rangée dans le lieu de chaque boisson.
            foreach (var (drinkId, quantity) in data.Current ?? [])
            {
                var venue = data.Venues.FirstOrDefault(v => v.Drinks?.Any(d => d.Id == drinkId) == true);
                if (venue is not null) (venue.Current ??= [])[drinkId] = quantity;
            }
        }

        if (data.Version < 4)
        {
            // « Apéritifs » devient « Alcools », où passent aussi le Blanc-coca et le Blanc-orange.
            foreach (var drink in data.Venues.SelectMany(v => v.Drinks ?? []))
            {
                if (drink.Category == DefaultData.LegacyAperitifs
                    || (drink.Category == DefaultData.Vins && DefaultData.MovedToAlcools.Any(drink.HasName)))
                    drink.Category = DefaultData.Alcools;
            }
        }

        if (data.Version < 5)
        {
            // Blanc-coca et Blanc-orange : verre droit et non plus verre à vin (sauf si changé à la main).
            foreach (var drink in data.Venues.SelectMany(v => v.Drinks ?? []))
            {
                if (drink.Glass == GlassType.Ballon && DefaultData.MovedToAlcools.Any(drink.HasName))
                    drink.Glass = GlassType.Tumbler;
            }
        }

        if (data.Version < 6)
        {
            // Le Café d'anciennes cartes était rangé dans les Softs : il passe dans les Boissons chaudes.
            foreach (var drink in data.Venues.SelectMany(v => v.Drinks ?? []))
            {
                if (drink.Category == DefaultData.Softs && drink.HasName("Café"))
                    drink.Category = DefaultData.BoissonsChaudes;
            }
        }

        data.Drinks = null;
        data.Current = null;
        data.Version = AppData.CurrentVersion;

        if (data.Venues.Count == 0)
            data.Venues.Add(new Venue { Name = DefaultData.FirstVenueName, Drinks = DefaultData.Drinks() });

        foreach (var venue in data.Venues)
        {
            if (string.IsNullOrWhiteSpace(venue.Name)) venue.Name = DefaultData.FirstVenueName;
            venue.Current ??= [];
            venue.Drinks = SortByCategory(venue.Drinks ?? []);
        }

        if (!data.Venues.Any(v => v.Id == data.CurrentVenueId)) data.CurrentVenueId = data.Venues[0].Id;
        return data;
    }

    /// <summary>Les boissons d'une même sorte restent côte à côte, les sortes connues dans l'ordre habituel,
    /// puis les sortes ajoutées à la main.</summary>
    private static List<Drink> SortByCategory(List<Drink> drinks) => drinks
        .GroupBy(d => d.Category)
        .OrderBy(g => Array.IndexOf(DefaultData.Categories, g.Key) is var i and >= 0 ? i : int.MaxValue)
        .SelectMany(g => g)
        .ToList();

    public string Export() => JsonSerializer.Serialize(Data, AppJsonContext.Default.AppData);

    /// <summary>Remplace toutes les données par celles d'une sauvegarde. Lève une
    /// <see cref="JsonException"/> si le fichier n'est pas une sauvegarde valide.</summary>
    public void Import(string json)
    {
        Data = Normalize(JsonSerializer.Deserialize(json, AppJsonContext.Default.AppData)
                         ?? throw new JsonException("Fichier vide."));
        Save();
    }

    public void Reset()
    {
        Data = DefaultData.Create();
        Save();
    }

    // ---------- Lieux (une carte par lieu) ----------

    public enum VenueSource { CopyCurrent, Default, Empty }

    public Venue CurrentVenue => Data.Venues.FirstOrDefault(v => v.Id == Data.CurrentVenueId) ?? Data.Venues[0];

    /// <summary>La carte du lieu choisi.</summary>
    public List<Drink> Drinks => CurrentVenue.Drinks;

    public void SwitchVenue(Guid venueId)
    {
        if (venueId == Data.CurrentVenueId || !Data.Venues.Any(v => v.Id == venueId)) return;
        Data.CurrentVenueId = venueId;
        Save();
    }

    /// <summary>Crée un lieu et le sélectionne. Sa carte part d'une copie de la carte actuelle,
    /// de la carte par défaut, ou de rien.</summary>
    public void AddVenue(string name, VenueSource source)
    {
        name = name.Trim();
        if (name.Length == 0) return;

        var drinks = source switch
        {
            VenueSource.CopyCurrent => Drinks.Select(d => d.Clone()).ToList(),
            VenueSource.Default => DefaultData.Drinks(),
            _ => []
        };
        var venue = new Venue { Name = name, Drinks = drinks };
        Data.Venues.Add(venue);
        Data.CurrentVenueId = venue.Id;
        Save();
    }

    public void RenameVenue(Guid venueId, string name)
    {
        name = name.Trim();
        if (name.Length == 0 || Data.Venues.FirstOrDefault(v => v.Id == venueId) is not { } venue) return;
        venue.Name = name;
        Save();
    }

    public Venue? FindVenue(string name) =>
        Data.Venues.FirstOrDefault(v => string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>La carte du lieu actuel, prête à être envoyée à un autre utilisateur.</summary>
    public SharedMenu CreateSharedMenu() => new()
    {
        Name = CurrentVenue.Name,
        Drinks = Drinks.Select(d => new SharedMenuDrink
        {
            Name = d.Name,
            Category = d.Category,
            Glass = d.Glass,
            Color = d.Color,
            Price = d.Price
        }).ToList()
    };

    /// <summary>Ajoute une carte reçue comme nouveau lieu, ou remplace la carte du lieu du même nom
    /// (sa tournée en cours est alors vidée). Le lieu devient le lieu actuel ; renvoie son nom.</summary>
    public string ImportSharedMenu(SharedMenu menu, bool replaceSameName)
    {
        var drinks = SortByCategory(menu.Drinks.Select(d => new Drink
        {
            Name = d.Name,
            Category = d.Category ?? DefaultData.Autres,
            Glass = d.Glass ?? GlassType.Tumbler,
            Color = d.Color ?? Drink.DefaultColor,
            Price = d.Price
        }).ToList());

        var venue = replaceSameName ? FindVenue(menu.Name) : null;
        if (venue is not null)
        {
            venue.Drinks = drinks;
            venue.Current.Clear();
        }
        else
        {
            venue = new Venue { Name = UniqueVenueName(menu.Name), Drinks = drinks };
            Data.Venues.Add(venue);
        }

        Data.CurrentVenueId = venue.Id;
        Save();
        return venue.Name;
    }

    /// <summary>« Buvette », puis « Buvette (2) », « Buvette (3) »… si le nom est déjà pris.</summary>
    private string UniqueVenueName(string name)
    {
        var candidate = name;
        for (var i = 2; FindVenue(candidate) is not null; i++) candidate = $"{name} ({i})";
        return candidate;
    }

    /// <summary>Supprime un lieu, sa carte et sa tournée en cours (jamais le dernier lieu).
    /// L'historique garde le nom du lieu.</summary>
    public void DeleteVenue(Guid venueId)
    {
        if (Data.Venues.Count <= 1 || Data.Venues.RemoveAll(v => v.Id == venueId) == 0) return;
        if (Data.CurrentVenueId == venueId) Data.CurrentVenueId = Data.Venues[0].Id;
        Save();
    }

    // ---------- Tournée en cours (celle du lieu choisi) ----------

    private Dictionary<Guid, int> Current => CurrentVenue.Current;

    public int QuantityOf(Guid drinkId) => Current.GetValueOrDefault(drinkId);

    private void AddQuantity(Guid drinkId, int quantity) => Current[drinkId] = QuantityOf(drinkId) + quantity;

    /// <summary>Boisson de la carte : même identifiant si fourni, sinon même nom.</summary>
    private Drink? FindDrink(string name, Guid? id = null) =>
        (id is Guid drinkId ? Drinks.FirstOrDefault(d => d.Id == drinkId) : null)
        ?? Drinks.FirstOrDefault(d => d.HasName(name));

    /// <summary>La tournée en cours, sous la même forme qu'une tournée de l'historique
    /// (lignes dans l'ordre de la carte, nombre de verres, total).</summary>
    public Round CurrentRound => currentRound ??= BuildCurrentRound();

    public int CurrentCount => CurrentRound.GlassCount;

    private Round BuildCurrentRound()
    {
        var payer = CurrentPayer;
        return new Round
        {
            Date = DateTime.Now,
            PayerId = payer?.Id,
            PayerName = payer?.Name,
            VenueName = CurrentVenue.Name,
            Lines = Drinks.Where(d => QuantityOf(d.Id) > 0).Select(d => new RoundLine
            {
                DrinkId = d.Id,
                DrinkName = d.Name,
                Glass = d.Glass,
                Color = d.Color,
                Quantity = QuantityOf(d.Id),
                UnitPrice = d.Price
            }).ToList()
        };
    }

    public void AddOne(Guid drinkId)
    {
        AddQuantity(drinkId, 1);
        Save();
    }

    public void RemoveOne(Guid drinkId)
    {
        var quantity = QuantityOf(drinkId) - 1;
        if (quantity <= 0) Current.Remove(drinkId);
        else Current[drinkId] = quantity;
        Save();
    }

    public void ClearCurrent()
    {
        Current.Clear();
        Data.CurrentPayerId = null;
        Save();
    }

    public Round? LastRound => Data.History.FirstOrDefault();

    /// <summary>« La même chose ! » : recharge la dernière tournée dans la carte du lieu actuel
    /// (même boisson, ou boisson du même nom si la tournée vient d'un autre lieu).</summary>
    public void RepeatLast()
    {
        if (LastRound is not { } last) return;
        Current.Clear();
        foreach (var line in last.Lines)
            if (FindDrink(line.DrinkName, line.DrinkId) is { } drink) AddQuantity(drink.Id, line.Quantity);
        Save();
    }

    /// <summary>Enregistre la tournée en cours dans l'historique et la vide.</summary>
    public Round? ValidateCurrent()
    {
        var round = BuildCurrentRound();
        if (round.Lines.Count == 0) return null;

        Data.History.Insert(0, round);
        Current.Clear();
        Data.CurrentPayerId = null;
        Save();
        return round;
    }

    // ---------- Envoyer / recevoir une commande ----------

    public SharedOrder CreateSharedOrder() => new()
    {
        Payer = CurrentPayer?.Name,
        Lines = Drinks.Where(d => QuantityOf(d.Id) > 0).Select(d => new SharedLine
        {
            Name = d.Name,
            Quantity = QuantityOf(d.Id),
            Category = d.Category,
            Glass = d.Glass
        }).ToList()
    };

    /// <summary>Charge une commande reçue dans la tournée en cours. Les boissons absentes de la carte y
    /// sont ajoutées. Renvoie le nombre de boissons ajoutées à la carte.</summary>
    public int ApplySharedOrder(SharedOrder order, bool replace)
    {
        if (replace) Current.Clear();

        var added = 0;
        foreach (var line in order.Lines)
        {
            var drink = FindDrink(line.Name);
            if (drink is null)
            {
                drink = new Drink
                {
                    Name = line.Name,
                    Category = line.Category ?? DefaultData.Autres,
                    Glass = line.Glass ?? GlassType.Tumbler,
                    Color = "#d8b98a"
                };
                InsertInCategory(drink);
                added++;
            }
            AddQuantity(drink.Id, line.Quantity);
        }

        // Si le payeur fait partie de mes amis présents, on le reprend.
        if (order.Payer is not null
            && PresentFriends.FirstOrDefault(f => string.Equals(f.Name, order.Payer, StringComparison.OrdinalIgnoreCase)) is { } payer)
            Data.CurrentPayerId = payer.Id;

        Save();
        return added;
    }

    // ---------- À qui le tour ? ----------

    public IEnumerable<Friend> PresentFriends => Data.Friends.Where(f => f.IsHere);

    /// <summary>Tournées payées, montant et dernière date par ami : un seul passage sur l'historique.</summary>
    public PayerStats StatsFor(Guid friendId) =>
        (payerStats ??= Data.History
            .Where(r => r.PayerId is not null)
            .GroupBy(r => r.PayerId!.Value)
            .ToDictionary(g => g.Key, g => new PayerStats(g.Count(), g.Sum(r => r.Total ?? 0), g.Max(r => r.Date))))
        .GetValueOrDefault(friendId);

    /// <summary>L'ami présent qui a payé il y a le plus longtemps (ou jamais).
    /// En cas d'égalité, l'ordre de la liste des amis départage.</summary>
    public Friend? SuggestedPayer => PresentFriends.OrderBy(f => StatsFor(f.Id).LastPaid).FirstOrDefault();

    /// <summary>Payeur de la tournée en cours : choisi à la main, sinon la suggestion.</summary>
    public Friend? CurrentPayer =>
        Data.CurrentPayerId is Guid id && Data.Friends.FirstOrDefault(f => f.Id == id && f.IsHere) is { } chosen
            ? chosen
            : SuggestedPayer;

    public void SetPayer(Guid? friendId)
    {
        Data.CurrentPayerId = friendId;
        Save();
    }

    // ---------- Carte ----------

    /// <summary>La carte groupée par sorte, dans l'ordre où les sortes apparaissent.</summary>
    public IEnumerable<IGrouping<string, Drink>> DrinkGroups => Drinks.GroupBy(d => d.Category);

    /// <summary>Sortes déjà utilisées, puis les sortes proposées par défaut.</summary>
    public IEnumerable<string> Categories =>
        Drinks.Select(d => d.Category).Concat(DefaultData.Categories).Distinct();

    public void UpsertDrink(Drink draft)
    {
        var category = string.IsNullOrWhiteSpace(draft.Category) ? DefaultData.Autres : draft.Category.Trim();
        var existing = Drinks.FirstOrDefault(d => d.Id == draft.Id);
        if (existing is null)
        {
            var drink = draft.Clone();
            drink.Category = category;
            InsertInCategory(drink);
        }
        else
        {
            existing.Name = draft.Name;
            existing.Glass = draft.Glass;
            existing.Color = draft.Color;
            existing.Price = draft.Price;
            if (existing.Category != category)
            {
                Drinks.Remove(existing);
                existing.Category = category;
                InsertInCategory(existing);
            }
        }
        Save();
    }

    /// <summary>Place la boisson à la fin de sa sorte (ou à la fin de la carte si la sorte est nouvelle).</summary>
    private void InsertInCategory(Drink drink)
    {
        var last = Drinks.FindLastIndex(d => d.Category == drink.Category);
        if (last < 0) Drinks.Add(drink);
        else Drinks.Insert(last + 1, drink);
    }

    /// <summary>Boissons de la carte par défaut qui ne sont pas (ou plus) sur la carte.</summary>
    public List<Drink> MissingDefaultDrinks => DefaultData.MissingFrom(Drinks);

    /// <summary>Ajoute à la carte les boissons par défaut manquantes, sans toucher au reste.</summary>
    public void AddMissingDefaultDrinks()
    {
        Drinks.AddRange(DefaultData.MissingFrom(Drinks));
        CurrentVenue.Drinks = SortByCategory(Drinks);
        Save();
    }

    public void DeleteDrink(Guid drinkId)
    {
        Drinks.RemoveAll(d => d.Id == drinkId);
        Current.Remove(drinkId);
        Save();
    }

    /// <summary>Monte ou descend une boisson à l'intérieur de sa sorte.</summary>
    public void MoveDrink(Guid drinkId, int delta)
    {
        var index = Drinks.FindIndex(d => d.Id == drinkId);
        var target = index + delta;
        if (index >= 0 && target >= 0 && target < Drinks.Count && Drinks[target].Category == Drinks[index].Category)
            Swap(Drinks, index, target);
    }

    // ---------- Amis ----------

    public void AddFriend(string name)
    {
        name = name.Trim();
        if (name.Length == 0) return;
        Data.Friends.Add(new Friend { Name = name });
        Save();
    }

    public void RenameFriend(Guid friendId, string name)
    {
        name = name.Trim();
        if (name.Length == 0 || Data.Friends.FirstOrDefault(f => f.Id == friendId) is not { } friend) return;
        friend.Name = name;
        Save();
    }

    public void ToggleHere(Guid friendId)
    {
        if (Data.Friends.FirstOrDefault(f => f.Id == friendId) is not { } friend) return;
        friend.IsHere = !friend.IsHere;
        Save();
    }

    public void DeleteFriend(Guid friendId)
    {
        Data.Friends.RemoveAll(f => f.Id == friendId);
        if (Data.CurrentPayerId == friendId) Data.CurrentPayerId = null;
        Save();
    }

    public void MoveFriend(Guid friendId, int delta)
    {
        var index = Data.Friends.FindIndex(f => f.Id == friendId);
        var target = index + delta;
        if (index >= 0 && target >= 0 && target < Data.Friends.Count) Swap(Data.Friends, index, target);
    }

    // ---------- Historique ----------

    public void DeleteRound(Guid roundId)
    {
        Data.History.RemoveAll(r => r.Id == roundId);
        Save();
    }

    public void ClearHistory()
    {
        Data.History.Clear();
        Save();
    }

    private void Swap<T>(List<T> list, int a, int b)
    {
        (list[a], list[b]) = (list[b], list[a]);
        Save();
    }
}
