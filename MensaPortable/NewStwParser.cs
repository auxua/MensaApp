using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using HtmlAgilityPack;

namespace MensaPortable
{
    public static class NewStwParser
    {
        public sealed class ParseResult
        {
            public bool Valid { get; }
            public List<Dish> Items { get; }
            public ParseResult(bool valid, List<Dish> items) { Valid = valid; Items = items; }
        }

        public static List<Dish> Parse(string html, string mensa, int mensaId, DateTime date) =>
            ParseDay(html, mensa, mensaId, date).Items;

        public static ParseResult ParseDay(string html, string mensa, int mensaId, DateTime date)
        {
            var result = new List<Dish>();
            if (string.IsNullOrWhiteSpace(html)) return new ParseResult(false, result);
            var document = new HtmlDocument();
            document.LoadHtml(html);
            var active = document.DocumentNode.SelectSingleNode("//*[contains(concat(' ',normalize-space(@class),' '),' msp-tab--active ')]//a");
            var href = HtmlEntity.DeEntitize(active?.GetAttributeValue("href", "") ?? "");
            if (!href.Contains("msp_mensa=" + mensaId, StringComparison.Ordinal) ||
                !href.Contains("msp_day=" + date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), StringComparison.Ordinal))
                return new ParseResult(false, result);
            var plan = document.DocumentNode.SelectSingleNode("//*[contains(concat(' ',normalize-space(@class),' '),' msp-plan ')]");
            if (plan == null) return new ParseResult(false, result);

            var rawDishes = plan.SelectNodes(".//li[contains(concat(' ',normalize-space(@class),' '),' msp-gericht ')]")?.ToList() ?? new List<HtmlNode>();
            foreach (var node in rawDishes)
            {
                var nameNode = ByClass(node, "msp-gericht-name");
                if (nameNode == null) continue;
                var categoryNode = ByClass(nameNode, "msp-gericht-kategorie");
                var category = Clean(categoryNode?.InnerText).TrimEnd(':');
                var nameCopy = nameNode.CloneNode(true);
                foreach (var unnecessary in nameCopy.SelectNodes(".//*[contains(concat(' ',normalize-space(@class),' '),' msp-gericht-kategorie ') or self::sup]") ?? Enumerable.Empty<HtmlNode>())
                    unnecessary.Remove();
                var name = Clean(nameCopy.InnerText);
                if (name.Length == 0) continue;
                var dish = new Dish(name, category, date.Date, mensa) { SideDish = false };
                dish.StudentPrice = ParsePrice(ByClass(node, "msp-preis-student")?.InnerText);
                dish.StaffPrice = ParsePrice(ByClass(node, "msp-preis-mitarbeiter")?.InnerText);
                dish.GuestPrice = ParsePrice(ByClass(node, "msp-preis-gast")?.InnerText);
                if (dish.StudentPrice.HasValue)
                    dish.Price = dish.StudentPrice.Value.ToString("0.00", CultureInfo.GetCultureInfo("de-DE")) + " €";
                foreach (var icon in node.SelectNodes(".//*[contains(concat(' ',normalize-space(@class),' '),' msp-diet-icon ')]") ?? Enumerable.Empty<HtmlNode>())
                {
                    var tag = Clean(icon.GetAttributeValue("aria-label", ""));
                    if (tag.Length > 0 && !dish.Tags.Any(t => t.Name == tag)) dish.Tags.Add(new DishTag { Name = tag });
                }
                result.Add(dish);
            }
            var rawSides = plan.SelectNodes(".//*[contains(concat(' ',normalize-space(@class),' '),' msp-beilagen ')]//*[contains(concat(' ',normalize-space(@class),' '),' msp-beilage-gruppe ')]")?.ToList() ?? new List<HtmlNode>();
            foreach (var group in rawSides)
            {
                var name = Clean(ByClass(group, "msp-beilage-werte")?.InnerText);
                if (name.Length == 0) continue;
                result.Add(new Dish(name, Clean(ByClass(group, "msp-beilage-label")?.InnerText).TrimEnd(':'), date.Date, mensa) { SideDish = true });
            }
            // msp-filter-empty is a generic filtering hint even on populated pages.
            // Only a specific closure/unavailability notice proves an empty day.
            var notice = plan.SelectSingleNode(".//*[contains(concat(' ',normalize-space(@class),' '),' msp-hinweis ')]");
            var closed = Regex.IsMatch(Clean(notice?.InnerText),
                @"\b(geschlossen|closed|keine\s+gerichte|keine\s+speisen|no\s+dishes|no\s+meals|nicht\s+verfügbar|not\s+available)\b",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            var validEmpty = result.Count > 0 || closed;
            return new ParseResult(validEmpty && rawDishes.Count + rawSides.Count == result.Count, result);
        }

        private static HtmlNode ByClass(HtmlNode node, string className) =>
            node.SelectSingleNode(".//*[contains(concat(' ',normalize-space(@class),' '),' " + className + " ')]");

        private static string Clean(string text) => Regex.Replace(HtmlEntity.DeEntitize(text ?? ""), @"\s+", " ").Trim();

        private static decimal? ParsePrice(string text)
        {
            var match = Regex.Match(text ?? "", @"\d+(?:[.,]\d{1,2})?");
            if (!match.Success) return null;
            return decimal.TryParse(match.Value.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ? value : null;
        }
    }
}
