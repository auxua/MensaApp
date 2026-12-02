using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace MensaPortable
{
    public static class DishesExtension
    {
        const string prefix = "<span class=\"menue-nutr\">+ ";

        public static void ExtractNutritionInfo(this Dish dish)
        {
            // Check for Nutrition info
            if (!dish.Name.StartsWith(prefix)) return;

            dish.NutritionInfo = new Nutrition();
            var splits = dish.Name.Split(new string[] { "<br />", "<br/>", "<div>" }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var inner in splits)
            {
                if (dish.NutritionInfo.Caloric == null && inner.StartsWith("<div class=\"nutr-info\">"))
                {
                    dish.NutritionInfo.Caloric = inner.Replace("<div class=\"nutr-info\">", "").Replace("Brennwert = ", "");
                }
                else if (dish.NutritionInfo.Caloric == null && inner.StartsWith("Brennwert"))
                    dish.NutritionInfo.Caloric = inner.Replace("Brennwert = ", "").Replace("</div>", "");
                else if (dish.NutritionInfo.Fat == null && inner.StartsWith("Fett"))
                    dish.NutritionInfo.Fat = inner.Replace("Fett = ", "").Replace("</div>", "");
                else if (dish.NutritionInfo.Carbohydrates == null && inner.StartsWith("Kohlenhydrate"))
                    dish.NutritionInfo.Carbohydrates = inner.Replace("Kohlenhydrate = ", "").Replace("</div>", "");
                else if (dish.NutritionInfo.Proteins == null && inner.StartsWith("Eiweiß"))
                    dish.NutritionInfo.Proteins = inner.Replace("Eiweiß = ", "").Replace("</div>", "");
            }
            // Cleanup name
            dish.Name = splits.First().Replace(prefix, "").Replace("<div class=\"nutr-info\">", "");

            // Cleanup different trailing texts
            if (String.IsNullOrWhiteSpace(dish.NutritionInfo.Proteins)) return;
            var pos = dish.NutritionInfo.Proteins.IndexOf("g");
            if (dish.NutritionInfo.Proteins.Length <= pos + 1) return;
            dish.NutritionInfo.Proteins = dish.NutritionInfo.Proteins.Remove(pos + 1);

        }
    }

    public class MenuDB
    {

        #region Singleton implementation

        private static MenuDB instance;

        private MenuDB()
        {
            this.Dishes = new List<Dish>();
        }

        public static MenuDB Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = new MenuDB();
                }
                return instance;
            }
        }

        #endregion

        #region Data Fields

        internal List<Dish> Dishes;

        #endregion

        #region QueryBuilder

        /// <summary>
        /// To query the DB, these QueryBuilder-Objects should be used to create the query
        /// </summary>
        public class QueryBuilder
        {
            private string Mensa = null;
            private DateTime date = default(DateTime);
            private string Kind = null;
            private bool SideDishes = true;
            private bool MainDishes = true;
            //private bool observed = false;

            public QueryBuilder ByMensa(string m)
            {
                this.Mensa = m;
                return this;
            }

            public QueryBuilder ByDate(DateTime d)
            {
                this.date = d;
                return this;
            }

            public QueryBuilder ByKind(string k)
            {
                this.Kind = k;
                return this;
            }

            public QueryBuilder NoSideDishes()
            {
                this.SideDishes = false;
                return this;
            }

            public QueryBuilder NoMainDishes()
            {
                this.MainDishes = false;
                return this;
            }

            /*public QueryBuilder AsObservable()
            {
                this.observed = true;
                return this;
            }*/


            public IList<Dish> ExecuteQuery()
            {
                // Get all items matching the Query
                List<Dish> list = MenuDB.Instance.Dishes.FindAll((x) =>
                {
                    // If Query-Date is set and the item is not matching
                    if ((this.date != default(DateTime)) && (!this.date.Equals(x.Date)))
                        return false;

                    if ((this.Kind != null) && (!(this.Kind == x.Kind)) && (!(x.IsSideDish)))
                        return false;

                    if ((!this.MainDishes) && (!x.IsSideDish))
                        return false;

                    if ((!this.SideDishes) && (x.IsSideDish))
                        return false;

                    if ((this.Mensa != null) && (x.Mensa != this.Mensa))
                        return false;

                    return true;
                });
                return list;
            }
        }

        #endregion     

        #region Importer

        public sealed class NewDayImportResult
        {
            public int ValidPages { get; set; }
            public int InvalidPages { get; set; }
            public int ImportedDishes { get; set; }
            public bool IsComplete(int expected, int received, bool downloadError) =>
                !downloadError && received == expected && ValidPages == expected &&
                InvalidPages == 0;
        }

        // A valid empty plan removes its old day; an invalid response leaves it untouched.
        public NewDayImportResult ImportNewDays(IEnumerable<(string Html, string Mensa, int MensaId, DateTime Date)> sources,
            DateTime? keepFrom = null, DateTime? keepThrough = null,
            IReadOnlyDictionary<(string Mensa, DateTime Date), (string Html, int MensaId)> englishPages = null)
        {
            var status = new NewDayImportResult();
            var replacements = new Dictionary<(string Mensa, DateTime Date), List<Dish>>();
            foreach (var source in sources)
            {
                var parsed = NewStwParser.ParseDay(source.Html, source.Mensa, source.MensaId, source.Date);
                if (!parsed.Valid) { status.InvalidPages++; continue; }
                if (englishPages != null && englishPages.TryGetValue((source.Mensa, source.Date.Date), out var englishPage))
                {
                    var english = NewStwParser.ParseDay(englishPage.Html, source.Mensa, englishPage.MensaId, source.Date);
                    if (english.Valid && CanPairTranslations(parsed.Items, english.Items))
                        for (var i = 0; i < parsed.Items.Count; i++)
                            parsed.Items[i].NameEnglish = english.Items[i].Name;
                }
                status.ValidPages++;
                status.ImportedDishes += parsed.Items.Count;
                replacements[(source.Mensa, source.Date.Date)] = parsed.Items;
            }
            if (replacements.Count == 0) return status;
            foreach (var pair in replacements)
            {
                Dishes.RemoveAll(d => d.Mensa == pair.Key.Mensa && d.Date.Date == pair.Key.Date);
                Dishes.AddRange(pair.Value);
            }
            if (keepFrom.HasValue) Dishes.RemoveAll(d => d.Date.Date < keepFrom.Value.Date);
            if (keepThrough.HasValue) Dishes.RemoveAll(d => d.Date.Date > keepThrough.Value.Date);
            return status;
        }

        // The website exposes no stable dish ID. Reject the entire translated day if
        // its ordered rows or price signatures differ; repeated prices alone are fine.
        private static bool CanPairTranslations(IReadOnlyList<Dish> german, IReadOnlyList<Dish> english)
        {
            if (german.Count != english.Count) return false;
            for (var i = 0; i < german.Count; i++)
            {
                var de = german[i];
                var en = english[i];
                if (de.IsSideDish != en.IsSideDish || de.StudentPrice != en.StudentPrice ||
                    de.StaffPrice != en.StaffPrice || de.GuestPrice != en.GuestPrice)
                    return false;
            }
            return true;
        }

        public bool ImportFromSources(Dictionary<string, string> sourcesFromMensa)
        {
            if (sourcesFromMensa == null || sourcesFromMensa.Count == 0) return false;
            foreach (KeyValuePair<string, string> s in sourcesFromMensa)
            {
                if (!ImportFromSource(s.Key, s.Value))
                    return false;
            }
            return true;
        }

        public bool ImportFromSource(string source, string MensaName)
        {
            try
            {
                /*
                *   Remark: Complete Regex matches computation takes a bit time,
                *   if there are no matches, it takes much time. 
                *   => Quick Fixes have better performance (for now)
                */

                // Quick Fix: If there are 10 "geschlossen", there is no data
                /*string haystack = source;
                string needle = "geschlossen";
                int needleCount = (haystack.Length - source.Replace(needle, "").Length) / needle.Length;
                if (needleCount > 9)
                    return true;*/

                // End of April 2016: STW changed Syntax, now every dish is listed with "geschlossen" - optimization invalid

                /*
                // Quick Fix: If there are 10 "Mensa geschlossen", there is no data
                string haystack = source;
                string needle = "Mensa geschlossen";
                int needleCount = (haystack.Length - source.Replace(needle, "").Length) / needle.Length;
                if (needleCount > 9)
                    return true;

                // Quick Fix 2: If there are 10 "Geschlossen wegen Umbauarbeiten", there is no data
                haystack = source;
                needle = "Geschlossen";
                needleCount = (haystack.Length - source.Replace(needle, "").Length) / needle.Length;
                if (needleCount > 9)
                    return true;*/

                // Remove newlines
                source = source.Replace("\n", " ");

                //string regex = "<h3 class=\"default-headline\">\\s*<a.*?>(.*?)<\\/a>";
                //string days = "<h3.*?>\\s*?<a.*?>\\s*?(.*?\\n.*?)\\s*?<\\/a>";
                string days = "<h3.*?>\\s*?<a.*?>\\s*?(.*?)\\s*?<\\/a>\\s*?<\\/h3>";
                //string regex = "<div.*?>\\s*?(<table.*?>.*?<\\/table>).*?(<table.*?>.*?<\\/table>).*?<\\/div>";

                /*
                 * 
                 * Groups:
                 *  1: Date
                 *  2: table of dishes
                 *  3: table of side dishes
                 * 
                 * */
                string regex = days + "\\s*?<div.*?>\\s*?(<table.*?>.*?<\\/table>).*?(<table.*?>.*?<\\/table>).*?<\\/div>";
                //Match match = Regex.Match(source, regex);

                MatchCollection matches = Regex.Matches(source, regex);

                string regexPopup = @"<div.id=.teaserpopup.*?<div.class=.container.*?<p>(.*?)</p>";
                var match = Regex.Match(source, regexPopup);
                string rawPopup = null;
                if (match.Success)
                {
                    rawPopup = match.Groups[1].Value;
                }

                foreach (Match m in matches)
                {
                    DateTime date = getDateFromDayString(m.Groups[1].Value);
                    if (!String.IsNullOrEmpty(rawPopup))
                        this.Dishes.Add(new Dish(rawPopup, "NOTE", date, MensaName));

                    this.Dishes.AddRange(getDishesFromTable(m.Groups[2].Value, MensaName, date));
                    this.Dishes.AddRange(getSideDishesFromTable(m.Groups[3].Value, date, MensaName));
                    //Console.WriteLine(m.Groups[1].Value + "||" + m.Groups[2].Value + "||" + m.Groups[3].Value);
                }


                return matches.Count > 0;
            }
            catch (Exception ex)
            {
                return false;
            }
        }

        private List<Dish> getSideDishesFromTable(string p, DateTime date, string MensaName, string popup = null)
        {
            List<Dish> list = new List<Dish>();
            /*
             * 
             * Groups:
             *  1: Dish kind
             *  2: Name of Dish
             * 
             * */

            // Regex for SPAN-based dishes with "oder"
            //string regex = "<tr.*?>.*?<td.*?>.*?<span.*?>(.*?)<\\/span>.*?<span.*?>(.*?)<\\/span>.*?<\\/td>.*?<\\/tr>";

            // Regex for SPAN-based dishes without "oder"
            //string regex = "<tr.*?>.*?<td.*?>.*?<span.*?>(.*?)<\\/span>.*?<span.*?>(.*?<span class=\"or\">oder<\\/span>.*?)<\\/span>.*?<\\/td>.*?<\\/tr>";
            //string regex = "<tr.*?>.*?<td.*?>.*?<span.*?>(.*?)<\\/span>.*?<span.*?>(.*?<span class=\"or\">oder<\\/span>.*?)<\\/span>\\s*<\\/td>.*?<\\/tr>";
            // New Regex - adapted to new STW page, also Side dishes may not have a kind name
            string regex = "<tr>.*?<span.*?>(.*?)<\\/span><span.*?>(.*?)<\\/span><\\/td>";


            //string regex = "<tr.*?>.*?<td.*?>(.*?)<\\/td>.*?<td.*?>(.*?)<\\/td>.*?<td><\\/td>.*?<\\/tr>";
            MatchCollection matches = Regex.Matches(p, regex);

            foreach (Match m in matches)
            {
                //Console.WriteLine(m.Groups[1].Value.Trim() + ": " + m.Groups[2].Value.Trim());
                Dish dish = new Dish(m.Groups[2].Value.Trim(), m.Groups[1].Value.Trim(), date, MensaName);
                // Not Continued by STW
                //dish.ExtractNutritionInfo();
                list.Add(dish);
            }
            return list;
        }

        private DateTime getDateFromDayString(string p)
        {
            var split = p.Split(',');
            var innersplit = split[1].Split('.');
            DateTime date = new DateTime(int.Parse(innersplit[2]), int.Parse(innersplit[1]), int.Parse(innersplit[0]));
            return date;
        }

        private List<Dish> getDishesFromTable(string p, string MensaName, DateTime date)
        {
            List<Dish> list = new List<Dish>();
            /*
             * 
             * Groups:
             *  1: Dish kind
             *  2: Name of Dish
             *  3: Nutrition Information
             *  4: Price
             * 
             * */
            //string regex = "<tr.*?>.*?<td.*?>(.*?)<\\/td>.*?<td.*?>(.*?)<\\/td>.*?<td.*?>(.*?)<\\/td>.*?<\\/tr>";
            //string regex = "<tr.*?>.*?<td.*?>.?*<span.*?>(.*?)<\\span>.*?<span.*?>(.*?)<\\/span>.*?<span.*?>(.*?)<\\/span>.*?<\\/td>.*?<\\/tr>";
            // Version 1.6.3 regex
            //string regex = "<tr.*?>.*?<td.*?>.*?<span.*?>(.*?)<\\/span>.*?<span.*?>(.*?)<\\/span>.*?<span.*?>(.*?)<\\/span>.*?<\\/td>.*?<\\/tr>";
            // New regex (new STW site, including Nutrition info)
            string regex = "<tr.*?>.*?<td.*?>.*?<span.*?>(.*?)<\\/span>.*?<span.*?><span.*?>(.*?)<\\/div>.*?<span.*?>(.*?)<\\/span>.*?<\\/td>.*?<\\/tr>";
            MatchCollection matches = Regex.Matches(p, regex);
            foreach (Match m in matches)
            {
                //Console.WriteLine(m.Groups[1].Value.Trim() + ": " + m.Groups[2].Value.Trim() + " for " + m.Groups[3].Value.Trim());
                //DataTypes.Dish dish = new DataTypes.Dish(m.Groups[2].Value.Trim(), m.Groups[1].Value.Trim(), date, MensaName, m.Groups[3].Value.Trim());
                Dish dish = new Dish(
                    m.Groups[2].Value.Trim(),
                    m.Groups[1].Value.Trim(),
                    date,
                    MensaName,
                    m.Groups[3].Value.Trim()
                    );
                dish.ExtractTags(m.Groups[0].Value);
                dish.ExtractNutritionInfo();
                list.Add(dish);
            }
            return list;
        }

        #endregion

        #region Store/Load interface

        public interface IStoreLoader
        {
            List<Dish> LoadDishes();

            bool StoreDishes(List<Dish> dishes);
        }

        public bool StoreDB(IStoreLoader sl)
        {
            return sl.StoreDishes(this.Dishes);
        }

        public bool LoadDB(IStoreLoader sl)
        {
            List<Dish> dishes = sl.LoadDishes();
            if (dishes == null)
                return false;

            Dishes.Clear();
            Dishes.AddRange(dishes);
            return true;
        }

        #endregion

        public void Reset(IStoreLoader sl)
        {
            this.Dishes.Clear();
            this.StoreDB(sl);
        }

        public void Reset()
        {
            this.Dishes.Clear();
        }

        public DateTime getNextAvailableDay(DateTime dt)
        {
            // In case of empty set (e.g. holidays), return old value;
            if (MenuDB.Instance.Dishes.Count == 0) return dt;

            // If there is an entry for today, return it
            if (MenuDB.Instance.Dishes.Exists(x => x.Date == dt)) return dt;

            Dish? nextDish = MenuDB.Instance.Dishes
                .Where(dish => dish.Date > dt)
                .OrderBy(dish => dish.Date)
                .FirstOrDefault();

            return nextDish?.Date ?? MenuDB.Instance.Dishes.Max(dish => dish.Date);


        }

        public DateTime getPreviousAvailableDay(DateTime dt)
        {
            //DateTime dt_back = dt;
            if (this.Dishes.Count == 0) return dt;
            dt = dt.Date;
            DateTime now = dt.Date.AddMonths(-2);
            //now = now.AddDays(-1);

            List<Dish> list = MenuDB.Instance.Dishes.FindAll((x) =>
            {

                // If Query-Date is set and the item is not matching
                if (DateTime.Compare(dt, x.Date) > 0)
                {
                    if (DateTime.Compare(now, x.Date) < 0)
                    {
                        now = x.Date;
                    }
                    return true;
                }
                return false;
            });

            /*if (DateTime.Compare(now, dt) == 0)
                return dt_back;*/

            if (DateTime.Compare(now, dt.Date.AddMonths(-1)) < 0)
                return dt;

            return now;
        }

        public bool IsOutdated()
        {
            if (MenuDB.Instance.Dishes.Count == 0)
                return true;
            return !MenuDB.Instance.Dishes.Any((x) =>
            {
                return (DateTime.Compare(x.Date, DateTime.Now.Date) >= 0);
            });

        }
    }
}
