using MensaPortable;
using Newtonsoft.Json;

namespace MensaConsole;

internal static class Program
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        Console.WriteLine("OK: " + message);
    }

    private static string Page(int id, string date, string category, string name, string prices, string sides = "") =>
        $"<ul><li class='msp-tab msp-tab--active'><a href='/essen/?msp_mensa={id}&amp;msp_day={date}'>day</a></li></ul>" +
        $"<div class='msp-plan'><ul class='msp-gerichte'><li class='msp-gericht'><span class='msp-diet-icon msp-diet-icon--vegan' aria-label='Vegan'></span>" +
        $"<span class='msp-gericht-name'><strong class='msp-gericht-kategorie'>{category}:</strong> {name} <sup>A</sup></span>" +
        $"<div class='msp-preise'>{prices}</div></li></ul>{sides}<p class='msp-filter-empty'>No dishes</p></div>";

    private static string TwoDishPage(int id, string date, string first, string second, string prices) =>
        Page(id, date, "Meal", first, prices).Replace("</div></li></ul>",
            $"</div></li><li class='msp-gericht'><span class='msp-gericht-name'><strong class='msp-gericht-kategorie'>Meal:</strong> {second}</span><div class='msp-preise'>{prices}</div></li></ul>");

    private static async Task Main(string[] args)
    {
        var date = new DateTime(2026, 12, 3);
        var prices = "<span class='msp-preis-student'>0,00 €</span><span class='msp-preis-mitarbeiter'>7,70 €</span><span class='msp-preis-gast'>8,30 €</span>";
        var sides = "<div class='msp-beilagen'><div class='msp-beilage-gruppe'><span class='msp-beilage-label'>Hauptbeilagen:</span><span class='msp-beilage-werte'>Reis</span></div></div>";
        var de = Page(3363, "2026-12-03", "Tellergericht", "Gemüse &amp; Reis", prices, sides);
        var parsed = NewStwParser.Parse(de, "Ahornstrasse", 3363, date);
        Check(parsed.Count == 2 && parsed[0].Name == "Gemüse & Reis", "DE-Gericht und Beilage");
        Check(parsed[0].StudentPrice == 0m && parsed[0].StaffPrice == 7.70m && parsed[0].GuestPrice == 8.30m, "drei Preise einschließlich 0,00");
        Check(parsed[0].StudentPriceDisplay.StartsWith("Studierende: "), "Studentenpreis beschriftet");
        Check(!parsed[0].IsSideDish && parsed[1].IsSideDish && parsed[0].Tags.Single().Name == "Vegan", "Beilagenstatus und Tag");
        var en = Page(7085, "2026-12-03", "Vegetarian", "Soup", "");
        var enDish = NewStwParser.Parse(en, "Academica", 7085, date).Single();
        Check(enDish.StudentPrice == null && !enDish.IsSideDish, "EN-Gericht ohne Preis bleibt Hauptgericht");
        Check(NewStwParser.Parse(en, "Academica", 7085, date.AddDays(1)).Count == 0, "abweichender Tag wird verworfen");
        var db = MenuDB.Instance;
        db.Reset();
        Check(db.ImportNewDays(new[] { (de, "Ahornstrasse", 3363, date) }).IsComplete(1, 1, false), "Import gültiger Seite");
        Check(!db.ImportNewDays(new[] { ("<html></html>", "Ahornstrasse", 3363, date) }).IsComplete(1, 1, false), "ungültiges HTML meldet Fehler");
        Check(!NewStwParser.ParseDay(emptyShell(), "Ahornstrasse", 3363, date).Valid, "leere Planhülle ohne Hinweis ist ungültig");
        Check(db.ImportNewDays(new[] { (de, "Ahornstrasse", 3363, date) }).IsComplete(1, 1, false) &&
              new MenuDB.QueryBuilder().ByMensa("Ahornstrasse").ExecuteQuery().Count == 2, "Cache bleibt erhalten und kein Duplikat");
        var filterOnly = "<li class='msp-tab msp-tab--active'><a href='/essen/?msp_mensa=3363&amp;msp_day=2026-12-03'>day</a></li><div class='msp-plan'><p class='msp-filter-empty'>Für die gewählte Filterung sind keine Gerichte verfügbar.</p></div>";
        var filterResult = db.ImportNewDays(new[] { (filterOnly, "Ahornstrasse", 3363, date) });
        Check(filterResult.InvalidPages == 1 &&
              new MenuDB.QueryBuilder().ByMensa("Ahornstrasse").ByDate(date).ExecuteQuery().Count == 2,
              "generischer Filtertext löscht keinen Cache");
        var empty = "<li class='msp-tab msp-tab--active'><a href='/essen/?msp_mensa=3363&amp;msp_day=2026-12-03'>day</a></li><div class='msp-plan'><p class='msp-hinweis'>Geschlossen</p></div>";
        var emptyResult = db.ImportNewDays(new[] { (empty, "Ahornstrasse", 3363, date) });
        Check(emptyResult.ValidPages == 1 && emptyResult.ImportedDishes == 0 &&
              new MenuDB.QueryBuilder().ByMensa("Ahornstrasse").ByDate(date).ExecuteQuery().Count == 0,
              "valider leerer Tag entfernt alte Gerichte");
        Check(emptyResult.IsComplete(1, 1, false), "valide geschlossene Tage gelten als vollständig");
        db.ImportNewDays(new[] { (de, "Ahornstrasse", 3363, date) });
        var partial = db.ImportNewDays(new[] { (de, "Ahornstrasse", 3363, date), ("<html></html>", "Academica", 3366, date) });
        Check(!partial.IsComplete(2, 2, false) && !partial.IsComplete(2, 1, true), "Parse- und HTTP-Teilantwort gelten nicht als vollständiger Abruf");
        Check(new MenuDB.QueryBuilder().ByMensa("Ahornstrasse").ByDate(date).ExecuteQuery().Count == 2,
              "gültige Daten bleiben bei Teilfehler erhalten");
        db.ImportNewDays(new[] { (Page(3363, "2026-11-23", "Alt", "Altgericht", prices), "Ahornstrasse", 3363, date.AddDays(-10)) });
        db.ImportNewDays(new[] { (de, "Ahornstrasse", 3363, date) }, date, date.AddDays(7));
        var retained = new MenuDB.QueryBuilder().ByMensa("Ahornstrasse").ExecuteQuery();
        Check(retained.Count == 2 && retained.All(d => d.Date >= date), "alte Cache-Tage entfernt, aktuelle erhalten");
        var legacy = JsonConvert.DeserializeObject<Dish>("{\"Name\":\"Alt\",\"Price\":null,\"Kind\":\"Beilage\"}")!;
        Check(legacy.IsSideDish, "altes JSON erkennt Beilage");
        Check(legacy.StudentPriceDisplay == null, "Legacy-Preis bleibt unverändert");
        legacy.Price = "2,50 €";
        Check(legacy.StudentPriceDisplay == "2,50 €", "Legacy-Preis-Fallback bleibt erhalten");
        Check(legacy.GetLocalizedName(System.Globalization.CultureInfo.GetCultureInfo("en-US")) == "Alt",
              "Altbestand ohne EN-Titel bleibt deutsch");
        var pairedDe = TwoDishPage(3363, "2026-12-03", "Erstes Gericht", "Zweites Gericht", prices);
        var pairedEn = TwoDishPage(7088, "2026-12-03", "First meal", "Second meal", prices);
        var englishPages = new Dictionary<(string Mensa, DateTime Date), (string Html, int MensaId)>
        {
            [("Ahornstrasse", date)] = (pairedEn, 7088)
        };
        db.Reset();
        db.ImportNewDays(new[] { (pairedDe, "Ahornstrasse", 3363, date) }, englishPages: englishPages);
        var bilingual = new MenuDB.QueryBuilder().ByMensa("Ahornstrasse").ByDate(date).ExecuteQuery();
        Check(bilingual.Count == 2 && bilingual[0].NameEnglish == "First meal" && bilingual[1].NameEnglish == "Second meal",
              "gleiche Preise werden nach Reihenfolge zugeordnet");
        Check(bilingual[0].GetLocalizedName(System.Globalization.CultureInfo.GetCultureInfo("en-US")) == "First meal" &&
              bilingual[0].GetLocalizedName(System.Globalization.CultureInfo.GetCultureInfo("de-DE")) == "Erstes Gericht",
              "Titel folgt App-Sprache");
        var restored = JsonConvert.DeserializeObject<Dish>(JsonConvert.SerializeObject(bilingual[0]))!;
        Check(restored.NameEnglish == "First meal" && restored.Name == "Erstes Gericht", "DE/EN-Titel bleiben im Cache erhalten");
        db.ImportNewDays(new[] { (pairedDe, "Ahornstrasse", 3363, date) });
        Check(new MenuDB.QueryBuilder().ByMensa("Ahornstrasse").ByDate(date).ExecuteQuery().All(d => d.NameEnglish == null),
              "fehlende EN-Seite fällt auf Deutsch zurück");
        englishPages[("Ahornstrasse", date)] = (pairedEn.Replace("7,70", "7,71"), 7088);
        db.ImportNewDays(new[] { (pairedDe, "Ahornstrasse", 3363, date) }, englishPages: englishPages);
        Check(new MenuDB.QueryBuilder().ByMensa("Ahornstrasse").ByDate(date).ExecuteQuery().All(d => d.NameEnglish == null),
              "abweichende Preisfolge verwirft alle EN-Titel des Tages");
        if (args.Length == 1 && args[0] == "--live")
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            foreach (var (path, id, mensa) in new[] { ("essen", 3366, "Academica"), ("en/food", 7085, "Academica"), ("essen", 3363, "Ahornstrasse") })
            {
                var html = await http.GetStringAsync($"https://www.studierendenwerk-aachen.de/{path}/?msp_mensa={id}&msp_day=2026-12-03");
                var dishes = NewStwParser.Parse(html, mensa, id, date);
                Check(dishes.Count > 0, $"Live {path}/{id}: {dishes.Count} Einträge");
                if (id == 3363) Check(dishes.Any(d => d.IsSideDish), "Live-Beilagen Ahornstrasse");
            }
        }
    }

    private static string emptyShell() => "<li class='msp-tab msp-tab--active'><a href='/essen/?msp_mensa=3363&amp;msp_day=2026-12-03'>day</a></li><div class='msp-plan'></div>";
}
