using System.Globalization;

namespace Tournee.Services;

/// <summary>Formats français écrits à la main : l'app n'embarque pas les données de culture
/// (InvariantGlobalization), ce qui allège le téléchargement.</summary>
public static class Format
{
    private static readonly string[] Days = ["dim.", "lun.", "mar.", "mer.", "jeu.", "ven.", "sam."];

    /// <summary>Montant avec virgule, sans symbole : « 3,50 ».</summary>
    public static string Amount(decimal value) =>
        value.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',');

    public static string Euro(decimal value) => Amount(value) + " €";

    /// <summary>Lit un prix tapé à la main : « 3,50 », « 3.5 », « 3,50 € ». Vide = pas de prix.</summary>
    public static bool TryParsePrice(string text, out decimal? price)
    {
        price = null;
        var cleaned = new string(text.Where(c => !char.IsWhiteSpace(c) && c != '€').ToArray()).Replace(',', '.');
        if (cleaned.Length == 0) return true;
        if (!decimal.TryParse(cleaned, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) || value > 9999)
            return false;
        price = Math.Round(value, 2);
        return true;
    }

    public static string Date(DateTime date) =>
        $"{Days[(int)date.DayOfWeek]} {date:dd'/'MM'/'yyyy} à {date:HH'h'mm}";

    public static string PluralWord(int count, string singular, string plural) => count > 1 ? plural : singular;

    public static string Plural(int count, string singular, string plural) =>
        $"{count} {PluralWord(count, singular, plural)}";
}
