using MensaApp.Resources.Strings;
using MensaPortable;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;


namespace MensaApp
{
    public class MensaAdapter
    {

        private IDialogService dialogService;

        public MensaAdapter(IDialogService dialog) => dialogService = dialog;

        public bool WasUpdatedToday => Preferences.Default.Get("NewStwLastFetch", "") == DateTime.Today.ToString("yyyy-MM-dd");

        public async Task<bool> CatchMensaDataAsync(bool forceRefresh = false)
        {
            AppLoadStoreMenuDB sl = new AppLoadStoreMenuDB();
            if (MenuDB.Instance.IsOutdated()) MenuDB.Instance.LoadDB(sl);

            // Check the latest Day of the data
            var today = DateTime.Today.ToString("yyyy-MM-dd");
            if (!forceRefresh && WasUpdatedToday)
                return true;

            // The data is Outdated! Try getting the new data
            try
            {
                var englishPages = new Dictionary<(string Mensa, DateTime Date), (string Html, int MensaId)>();
                var sources = await GetSourcesAsync(englishPages: englishPages);
                var imported = await Task.Run(() => MenuDB.Instance.ImportNewDays(sources, DateTime.Today, DateTime.Today.AddDays(7), englishPages));
                if (imported.ValidPages == 0) return false;
                if (!MenuDB.Instance.StoreDB(sl)) return false;
                if (!imported.IsComplete(45, sources.Count, DownloadError))
                    return false;
                Preferences.Default.Set("NewStwLastFetch", today);
                return true;
            }
            catch (Exception ex)
            {
                return false;
            }
        }

        /// <summary>
        /// All known canteens and the corrsponding URL
        /// </summary>
        public Dictionary<string, Uri> Mensen = new Dictionary<string, Uri>()
        {
            { "Academica", new Uri("https://www.studierendenwerk-aachen.de/essen/?msp_mensa=3366")},
            { "Ahornstrasse", new Uri("https://www.studierendenwerk-aachen.de/essen/?msp_mensa=3363")},
            { "Bistro", new Uri("https://www.studierendenwerk-aachen.de/essen/?msp_mensa=6138")},
            { "Bayernallee", new Uri("https://www.studierendenwerk-aachen.de/essen/?msp_mensa=3365")},
            { "Eupener Straße", new Uri("https://www.studierendenwerk-aachen.de/essen/?msp_mensa=3362")},
            { "Mensa Vita", new Uri("https://www.studierendenwerk-aachen.de/essen/?msp_mensa=3361")},
            { "Mensa Jülich", new Uri("https://www.studierendenwerk-aachen.de/essen/?msp_mensa=3364")},
            { "KMSC", new Uri("https://www.studierendenwerk-aachen.de/essen/?msp_mensa=3359")},
            { "Südpark", new Uri("https://www.studierendenwerk-aachen.de/essen/?msp_mensa=3360")},
			/*{ "Forum Cafete", new Uri("https://www.studierendenwerk-aachen.de/speiseplaene/forum-w.html")},*/
        };

        private static readonly Dictionary<string, int> EnglishMensaIds = new()
        {
            ["Bistro"] = 7084, ["Academica"] = 7085, ["Ahornstrasse"] = 7088,
            ["Bayernallee"] = 7086, ["Eupener Straße"] = 7089, ["Mensa Jülich"] = 7087,
            ["KMSC"] = 7091, ["Südpark"] = 7090, ["Mensa Vita"] = 6924
        };

        public List<string> GetAllMensen()
            => Mensen.Keys.ToList();

        public List<string> GetActiveMensen()
        {
            var all = GetAllMensen();
            List<string> mens = new List<string>();
            foreach (var item in all)
                if (App.MensaActive(item))
                    mens.Add(item);
            return mens;
        }

        /// <summary>
        /// Gets the next Mensa (sorted by the dictionary) of the provided one.
        ///     Checks for enabled canteens
        /// </summary>
        public string getNextMensaName(string name)
        {
            // Idea: iterate thhrough the dict and get the first item, that is after the name-mensa
            bool flag = false;
            string newMensa = null;
            foreach (var mens in Mensen.Keys)
            {
                if (flag)
                {
                    // add config-cehck here
                    if (!App.MensaActive(mens))
                        continue;
                    newMensa = mens;
                    break;
                }
                if (mens == name)
                    flag = true;
            }

            if (newMensa != null)
                return newMensa;

            foreach (var mens in Mensen.Keys)
            {
                // add config-Check here
                if (App.MensaActive(mens))
                    return mens;
            }

            // every Mensa is deactivated...
            return name;
        }

        /// <summary>
        /// Gets the previous Mensa (sorted by the dictionary) of the provided one.
        ///     Checks for enabled canteens
        /// </summary>
        public string getPreviousMensaName(string name)
        {
            // Idea: iterate thhrough the dict and get the first item, that is before the name-mensa
            string newMensa = null;
            foreach (var mens in Mensen.Keys)
            {
                if (mens == name)
                    break;

                // Add config-check here
                if (!App.MensaActive(mens))
                    continue;
                newMensa = mens;
            }

            if (newMensa != null)
                return newMensa;

            newMensa = name;

            foreach (var mens in Mensen.Keys)
            {
                // add config-Check here
                if (App.MensaActive(mens))
                    newMensa = mens;
            }

            // every Mensa is deactivated...
            return newMensa;
        }

        public bool DownloadError = false;

        /*

        /// <summary>
        /// creates a dictionary of the web source text and the MensaName
        /// </summary>
        private async Task<Dictionary<string, string>> getSourcesAsync(Dictionary<string, Uri> urls)
        {
            // Policy (input): urls.keys == MensaName, urls.Value == Uri of the plan
            // Policy (output): key==source, Value == MensaName
            DownloadError = false;
            int downloads = 0;
            Dictionary<string, string> dict = new Dictionary<string, string>();

            Mutex mutex = new Mutex();

            foreach (KeyValuePair<string, Uri> tuple in urls)
            {
                WebClient client = new WebClient();
                client.Encoding = Encoding.UTF8;
                //client.DownloadStringCompleted += client_DownloadStringCompleted;
                client.DownloadStringCompleted += ((object sender, DownloadStringCompletedEventArgs e) =>
                {
                    try
                    {
                        // Error occured?
                        if (e.Error != null)
                        {
                            DownloadError = true;
                        }
                        else
                        {
                            // No error -> Add to dict.
                            string result = e.Result;
                            mutex.WaitOne();
                            dict.Add(result, tuple.Key);
                            mutex.ReleaseMutex();
                        }

                    }
                    catch (Exception)
                    {
                        // Error while getting data. Set flag!
                        DownloadError = true;
                    }
                    finally
                    {
                        // In every case, count this for a finished task
                        mutex.WaitOne();
                        downloads++;
                        mutex.ReleaseMutex();
                    }
                });
                client.DownloadStringAsync(tuple.Value);
            }

            // Wait for the actions to complete
            while (downloads != urls.Count)
            {
                await Task.Delay(200);
                //Thread.Sleep(200);
            }

            string message = AppRessources.DownloadFail;

            if (DownloadError)
            {
                // Check for errors, inform user!
                await dialogService.ShowErrorAsync(message);
            }

            return dict;

        }

        */

        private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(12) };

        /// <summary>
        /// creates a dictionary of the web source text and the MensaName
        /// </summary>
        public async Task<List<(string Html, string Mensa, int MensaId, DateTime Date)>> GetSourcesAsync(
            CancellationToken ct = default,
            IDictionary<(string Mensa, DateTime Date), (string Html, int MensaId)>? englishPages = null)
        {
            DownloadError = false;
            var date = DateTime.Today;
            var days = new List<DateTime>();
            while (days.Count < 5)
            {
                if (date.DayOfWeek != DayOfWeek.Saturday && date.DayOfWeek != DayOfWeek.Sunday) days.Add(date);
                date = date.AddDays(1);
            }
            using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
            budget.CancelAfter(TimeSpan.FromSeconds(60));
            using var concurrency = new SemaphoreSlim(3);
            async Task<(string Html, string Mensa, int MensaId, DateTime Date)?> FetchAsync(string name, Uri baseUri, DateTime day)
            {
                try
                {
                    await concurrency.WaitAsync(budget.Token);
                    try
                    {
                        var id = int.Parse(System.Web.HttpUtility.ParseQueryString(baseUri.Query)["msp_mensa"]!);
                        var uri = new Uri(baseUri + "&msp_day=" + day.ToString("yyyy-MM-dd"));
                        return (await _http.GetStringAsync(uri, budget.Token), name, id, day);
                    }
                    finally { concurrency.Release(); }
                }
                catch (Exception) { DownloadError = true; return null; }
            }
            var requests = days.SelectMany(day => Mensen.Select(mensa => FetchAsync(mensa.Key, mensa.Value, day))).ToArray();
            async Task<(string Mensa, DateTime Date, string Html, int MensaId)?> FetchEnglishAsync(string name, int id, DateTime day)
            {
                try
                {
                    await concurrency.WaitAsync(budget.Token);
                    try
                    {
                        var uri = new Uri($"https://www.studierendenwerk-aachen.de/en/food/?msp_mensa={id}&msp_day={day:yyyy-MM-dd}");
                        return (name, day.Date, await _http.GetStringAsync(uri, budget.Token), id);
                    }
                    finally { concurrency.Release(); }
                }
                catch (Exception) { return null; } // English is optional; German import must remain usable.
            }
            var englishRequests = englishPages == null
                ? Array.Empty<Task<(string Mensa, DateTime Date, string Html, int MensaId)?>>()
                : days.SelectMany(day => Mensen.Keys.Select(name => FetchEnglishAsync(name, EnglishMensaIds[name], day))).ToArray();
            var responses = await Task.WhenAll(requests);
            var englishResponses = await Task.WhenAll(englishRequests);
            if (englishPages != null)
                foreach (var response in englishResponses)
                    if (response.HasValue)
                    {
                        var page = response.Value;
                        englishPages[(page.Mensa, page.Date)] = (page.Html, page.MensaId);
                    }
            var results = responses.Where(response => response.HasValue).Select(response => response.GetValueOrDefault()).ToList();

            if (DownloadError)
                await dialogService.ShowErrorAsync(AppRessources.DownloadFail);

            return results;
        }
    }

}
