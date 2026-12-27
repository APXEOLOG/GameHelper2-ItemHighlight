// <copyright file="Filters.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace ItemHighlight
{
    using System.Net;
    using System.Reflection;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.RegularExpressions;
    using Newtonsoft.Json;
    using Newtonsoft.Json.Linq;

    /// <summary>Why a filter can't be used, in words for the player.</summary>
    internal sealed class FilterException(string message) : Exception(message);

    /// <summary>What a filter file holds: a heading and rules. It is only data; nothing in it is ever run.</summary>
    /// <param name="Skipped">How many rules this version of the plugin can't follow.</param>
    internal sealed record FilterFile(string Name, string Author, string About, string Updated, string League, Look Look, List<Rule> Rules, int Skipped)
    {
        /// <summary>The newest layout this version reads.</summary>
        public const int Format = 1;
        private const int MaxRules = 5000;
        private const int MaxMods = 100;
        private static readonly HashSet<string> RuleFields = FieldsOf(typeof(Rule));
        private static readonly HashSet<string> ItemFields = FieldsOf(typeof(RuleItem));
        private static readonly HashSet<string> ModFields = FieldsOf(typeof(RuleMod));

        /// <summary>Reads a filter file, or a plain list of rules as made by "Copy all".</summary>
        public static FilterFile Parse(string text, string fallbackName)
        {
            if (text.TrimStart().StartsWith('<')) throw new FilterException("The link leads to a web page, not to a filter file.");
            JToken root;
            try
            {
                // Dates stay as they were written.
                using var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None, MaxDepth = 32 };
                root = JToken.Load(reader);
                while (reader.Read())
                {
                    if (reader.TokenType != JsonToken.Comment) throw new FilterException("The file isn't a filter: it goes on after its end.");
                }
            }
            catch (JsonException ex)
            {
                throw new FilterException($"The file can't be read: {ex.Message}");
            }

            var head = root as JObject;
            if (head?["format"] is { } format && !(format.Type == JTokenType.Integer && (long)format is >= 1 and <= Format))
            {
                throw new FilterException("The filter needs a newer version of this plugin.");
            }

            if ((root as JArray ?? head?["rules"] as JArray) is not { Count: > 0 } list) throw new FilterException("The file has no rules.");
            if (list.Count > MaxRules) throw new FilterException($"The filter has more than {MaxRules} rules.");
            var rules = new List<Rule>();
            foreach (var entry in list)
            {
                if (ReadRule(entry) is { } rule) rules.Add(rule);
            }

            if (rules.Count == 0) throw new FilterException("None of the filter's rules work with this version of the plugin.");
            string Head(string key, int length) => head?[key] is JValue { Type: JTokenType.String } value ? Clean((string)value!, length) : string.Empty;
            var name = Head("name", 60);
            return new FilterFile(name.Length > 0 ? name : Clean(fallbackName, 60), Head("author", 40), Head("about", 400), Head("updated", 30), Head("league", 60), Look.Read(head?["look"]), rules, list.Count - rules.Count);
        }

        /// <summary>The player's rules as a file to share.</summary>
        public static string ToText(string name, string author, DateTime updated, Look look, IEnumerable<Rule> rules) => JsonConvert.SerializeObject(
            new { format = Format, name, author, about = string.Empty, updated = updated.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), look, rules }, Formatting.Indented);

        /// <summary>
        ///     Null for a rule with anything unknown in it. Leaving out just the unknown part would be worse: without
        ///     one of its conditions a rule marks too many items.
        /// </summary>
        private static Rule? ReadRule(JToken token)
        {
            if (token is not JObject json || !OnlyHas(json, RuleFields)) return null;
            foreach (var (key, fields) in new[] { ("items", ItemFields), ("mods", ModFields) })
            {
                if (json[key] is not { Type: not JTokenType.Null } parts) continue;
                if (parts is not JArray array || array.Count > MaxMods || !array.All(p => p is JObject o && OnlyHas(o, fields))) return null;
            }

            if (RuleSet.FromText(json.ToString(Formatting.None)) is not { Count: 1 } read || read[0] is not { IsEmpty: false } rule) return null;

            // Parts without an id were left out of the rule, which would make it looser.
            if (rule.Items.Count != (json["items"] as JArray ?? new JArray()).Count || rule.Mods.Count != (json["mods"] as JArray ?? new JArray()).Count) return null;
            if (rule.Icon.Length > 0 && !Marks.Icons.Contains(rule.Icon)) return null;
            if (rule.MinTotals?.Keys.Any(k => !Totals.All.Any(t => t.Key == k)) == true) return null;
            if (rule.Mods.Exists(m => !Enum.IsDefined(m.Need))) return null;
            rule.Name = Clean(rule.Name, 80);
            rule.Label = Clean(rule.Label, 16);
            rule.Group = Clean(rule.Group, 40);
            rule.Description = Clean(rule.Description, 200);
            return rule;
        }

        private static bool OnlyHas(JObject json, HashSet<string> fields) => json.Properties().All(p => fields.Contains(p.Name));

        private static HashSet<string> FieldsOf(Type type) =>
            type.GetFields().Select(f => f.GetCustomAttribute<JsonPropertyAttribute>()?.PropertyName).OfType<string>().ToHashSet(StringComparer.Ordinal);

        private static string Clean(string text, int length)
        {
            var clean = new string(text.Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
            return clean.Length <= length ? clean : clean[..length];
        }
    }

    /// <summary>Turns the links people copy from a browser into links to the file itself.</summary>
    internal static partial class FilterLink
    {
        /// <summary>The link to download.</summary>
        public static string Resolve(string text)
        {
            text = text.Trim();
            if (!text.Contains("://", StringComparison.Ordinal)) text = "https://" + text;
            if (!Uri.TryCreate(text, UriKind.Absolute, out var link) || link.Host.Length == 0) throw new FilterException("That isn't a link.");

            // A filter's author can try a file on their own computer, everything else has to be encrypted.
            if (link.Scheme != Uri.UriSchemeHttps && !(link.Scheme == Uri.UriSchemeHttp && link.IsLoopback)) throw new FilterException("The link has to start with https://");
            if (link.UserInfo.Length > 0) throw new FilterException("The link must not hold a user name or password.");
            var parts = link.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            switch (link.Host.ToLowerInvariant())
            {
                case "github.com" or "www.github.com":
                    if (parts.Length < 5 || parts[2] is not ("blob" or "raw")) throw new FilterException("Open the filter file on GitHub and copy the link to that page.");
                    return $"https://raw.githubusercontent.com/{parts[0]}/{parts[1]}/{string.Join('/', parts[3..])}";
                case "gist.github.com":
                    if (parts.Length < 2) throw new FilterException("Open the Gist and copy the link to that page.");
                    return $"https://gist.githubusercontent.com/{parts[0]}/{parts[1]}/raw";
                case "gist.githubusercontent.com" when parts.Length >= 4 && parts[2] == "raw" && Commit().IsMatch(parts[3]):
                    // The Raw button links to one version of the file, which would never change.
                    return $"https://gist.githubusercontent.com/{parts[0]}/{parts[1]}/raw{(parts.Length > 4 ? "/" + string.Join('/', parts[4..]) : string.Empty)}";
                default:
                    return link.GetLeftPart(UriPartial.Query);
            }
        }

        /// <summary>Whether the link names one version of a file on GitHub, which never changes.</summary>
        public static bool IsFixed(string url) => Uri.TryCreate(url, UriKind.Absolute, out var link) && link.Host == "raw.githubusercontent.com" &&
            link.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries) is { Length: >= 4 } parts && Commit().IsMatch(parts[2]);

        /// <summary>The file's name, for filters that don't have one of their own.</summary>
        public static string NameOf(string url) =>
            Uri.TryCreate(url, UriKind.Absolute, out var link) ? Path.GetFileNameWithoutExtension(Uri.UnescapeDataString(link.AbsolutePath)) is { Length: > 0 } name ? name : link.Host : url;

        [GeneratedRegex("^[0-9a-f]{40}$")]
        private static partial Regex Commit();
    }

    /// <summary>An entry in the order of filters: someone's filter, or the player's own rules.</summary>
    internal sealed class Filter
    {
        /// <summary>The link to the file; empty for the player's own rules.</summary>
        [JsonProperty("url")]
        public string Url = string.Empty;

        [JsonProperty("on")]
        public bool Enabled = true;

        /// <summary>The server's mark for the version we have.</summary>
        [JsonProperty("etag", NullValueHandling = NullValueHandling.Ignore)]
        public string? ETag;

        /// <summary>When the server says the file was changed; used if it has no <see cref="ETag" />.</summary>
        [JsonProperty("modified", NullValueHandling = NullValueHandling.Ignore)]
        public string? Modified;

        /// <summary>When the server last answered.</summary>
        [JsonProperty("checked", NullValueHandling = NullValueHandling.Ignore)]
        public DateTime? Checked;

        /// <summary>When the file last turned out to be different.</summary>
        [JsonProperty("changed", NullValueHandling = NullValueHandling.Ignore)]
        public DateTime? Changed;

        /// <summary>How the player's own rules look; only used in that entry.</summary>
        [JsonProperty("look", NullValueHandling = NullValueHandling.Ignore)]
        public JObject? SavedLook;

        /// <summary>Whether to draw a filter like the player's own rules instead of as its author wants.</summary>
        [JsonProperty("useMyLook", DefaultValueHandling = DefaultValueHandling.Ignore)]
        public bool UseMyLook;

        /// <summary>What the player switched on or off: rules by <see cref="Rule.Conditions" />, and whole groups by <see cref="GroupKey" />.</summary>
        [JsonProperty("switched")]
        public Dictionary<string, bool> Switched = new();

        [JsonIgnore]
        public FilterFile? File;

        /// <summary>What was downloaded, to see whether a new download is different.</summary>
        [JsonIgnore]
        public string? Text;

        [JsonIgnore]
        public string Error = string.Empty;

        [JsonIgnore]
        public int Failures;

        [JsonIgnore]
        public DateTime NextCheck;

        /// <summary>Marks a group in <see cref="Switched" />; no rule's conditions start like this.</summary>
        public static string GroupKey(string group) => "group:" + group;

        [JsonIgnore]
        public bool IsMine => this.Url.Length == 0;

        [JsonIgnore]
        public string Title => this.File?.Name ?? FilterLink.NameOf(this.Url);
    }

    /// <summary>What came of asking a server for a filter. All empty when the file is still the same.</summary>
    internal sealed record Download(string Url, string? Text = null, FilterFile? File = null, string? ETag = null, string? Modified = null, string Error = "");

    /// <summary>
    ///     The filters the player subscribed to, their order, and the last good copy of each. Downloads run in the
    ///     background; everything else has to be called from one thread.
    /// </summary>
    internal sealed class FilterStore : IDisposable
    {
        private const int MaxBytes = 4 * 1024 * 1024;
        private const int MaxFilters = 50;
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);
        private static readonly TimeSpan Interval = TimeSpan.FromHours(1);
        private static readonly TimeSpan FirstRetry = TimeSpan.FromMinutes(5);
        private readonly string folder;
        private readonly CancellationTokenSource stop = new();
        private readonly Dictionary<Filter, Task<Download>> running = new();

        // No cookies, and no name of the program: the server only learns what any download tells it.
        private readonly HttpClient http = new(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All, UseCookies = false, MaxAutomaticRedirections = 5 })
        {
            Timeout = System.Threading.Timeout.InfiniteTimeSpan,
        };

        private Task<Download>? lookup;

        public FilterStore(string folder)
        {
            this.folder = folder;
            this.Load();
        }

        /// <summary>Gets the filters and the player's own rules; the first match in this order marks an item.</summary>
        public List<Filter> All { get; private set; } = new();

        /// <summary>Gets how the player's own rules look. Call <see cref="Save" /> after changing it.</summary>
        public Look MyLook { get; private set; } = new();

        /// <summary>Gets the filter that was looked up, to show before subscribing.</summary>
        public Download? Found { get; private set; }

        /// <summary>Gets what went wrong with the files on this computer.</summary>
        public string Problem { get; private set; } = string.Empty;

        public bool LookingUp => this.lookup != null;

        private string ListPath => Path.Join(this.folder, "filters.json");

        public bool IsChecking(Filter filter) => this.running.ContainsKey(filter);

        /// <summary>The rules of everything that is switched on, best first.</summary>
        public List<Rule> Active(List<Rule> mine)
        {
            var active = new List<Rule>();
            foreach (var filter in this.All.Where(f => f.Enabled))
            {
                var look = filter.IsMine || filter.UseMyLook ? this.MyLook : filter.File?.Look ?? Look.Default;
                foreach (var rule in filter.IsMine ? mine : filter.File?.Rules ?? new List<Rule>())
                {
                    rule.Look = look;
                    active.Add(rule);
                }
            }

            return active;
        }

        /// <summary>The filter a rule is from; null for the player's own.</summary>
        public Filter? SourceOf(Rule rule) => this.All.Find(f => f.File?.Rules.Contains(rule) == true);

        /// <summary>Takes over finished downloads and starts the ones that are due. True when rules changed.</summary>
        public bool Tick(DateTime now)
        {
            if (this.lookup is { IsCompleted: true } looked)
            {
                this.lookup = null;
                this.Found = looked.GetAwaiter().GetResult();
            }

            var changed = false;
            foreach (var (filter, task) in this.running.Where(r => r.Value.IsCompleted).ToList())
            {
                this.running.Remove(filter);
                if (this.All.Contains(filter)) changed |= this.Take(filter, task.GetAwaiter().GetResult(), now);
            }

            foreach (var filter in this.All)
            {
                if (!filter.IsMine && filter.Enabled && now >= filter.NextCheck) this.Check(filter);
            }

            return changed;
        }

        /// <summary>Asks the server now, whenever the last time was.</summary>
        public void Check(Filter filter)
        {
            if (filter.IsMine || this.running.ContainsKey(filter)) return;

            // Without the copy, "not modified" would leave us with nothing.
            var have = filter.File != null;
            this.running[filter] = Task.Run(() => this.Get(filter.Url, have ? filter.ETag : null, have ? filter.Modified : null));
        }

        /// <summary>Downloads a filter without subscribing to it.</summary>
        public void LookUp(string link)
        {
            if (this.lookup != null) return;
            this.Found = null;
            string url;
            try
            {
                url = FilterLink.Resolve(link);
                if (this.All.Exists(f => f.Url == url)) throw new FilterException("You already have this filter.");
                if (this.All.Count > MaxFilters) throw new FilterException($"You can have up to {MaxFilters} filters.");
            }
            catch (FilterException ex)
            {
                this.Found = new Download(string.Empty, Error: ex.Message);
                return;
            }

            this.lookup = Task.Run(() => this.Get(url, null, null));
        }

        public void Forget() => this.Found = null;

        /// <summary>Subscribes to the filter that was looked up.</summary>
        public void Subscribe(DateTime now)
        {
            if (this.Found is not { File: not null } found) return;
            this.Found = null;
            if (this.All.Exists(f => f.Url == found.Url)) return;
            var filter = new Filter { Url = found.Url };
            this.All.Add(filter);
            this.Take(filter, found, now);
        }

        public void Remove(Filter filter)
        {
            if (filter.IsMine || !this.All.Remove(filter)) return;
            try
            {
                File.Delete(this.CopyPath(filter));
            }
            catch (IOException)
            {
                // A copy nobody uses does no harm.
            }

            this.Save();
        }

        public void Move(Filter filter, int by)
        {
            var from = this.All.IndexOf(filter);
            var to = from + by;
            if (from < 0 || to < 0 || to >= this.All.Count) return;
            (this.All[from], this.All[to]) = (this.All[to], this.All[from]);
            this.Save();
        }

        /// <summary>Switches rules of a filter. It is remembered by what they ask for, so it outlives an update with new prices.</summary>
        public void Switch(Filter filter, IEnumerable<Rule> rules, bool on)
        {
            foreach (var key in rules.Select(r => r.Conditions).ToHashSet(StringComparer.Ordinal)) filter.Switched[key] = on;
            ApplySwitches(filter);
            this.Save();
        }

        /// <summary>Switches a whole group of a filter, along with the rules that updates add to it.</summary>
        public void SwitchGroup(Filter filter, string group, bool on)
        {
            foreach (var rule in filter.File?.Rules.Where(r => r.Group == group) ?? Array.Empty<Rule>()) filter.Switched.Remove(rule.Conditions);
            filter.Switched[Filter.GroupKey(group)] = on;
            ApplySwitches(filter);
            this.Save();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(this.folder);
                this.All.Find(f => f.IsMine)!.SavedLook = JObject.FromObject(this.MyLook);
                Write(this.ListPath, JsonConvert.SerializeObject(this.All, Formatting.Indented));
                this.Problem = string.Empty;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                this.Problem = $"The list of filters can't be saved: {ex.Message}";
            }
        }

        public void Dispose()
        {
            this.stop.Cancel();
            this.http.Dispose();
        }

        private static void Write(string path, string text)
        {
            File.WriteAllText(path + ".new", text);
            File.Move(path + ".new", path, true);
        }

        private static void ApplySwitches(Filter filter)
        {
            foreach (var rule in filter.File?.Rules ?? new List<Rule>())
            {
                if (filter.Switched.TryGetValue(rule.Conditions, out var on) || (rule.Group.Length > 0 && filter.Switched.TryGetValue(Filter.GroupKey(rule.Group), out on))) rule.Enabled = on;
            }
        }

        private string CopyPath(Filter filter) =>
            Path.Join(this.folder, "filters", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(filter.Url)))[..16].ToLowerInvariant() + ".json");

        private void Load()
        {
            try
            {
                if (File.Exists(this.ListPath))
                {
                    this.All = (JsonConvert.DeserializeObject<List<Filter?>>(File.ReadAllText(this.ListPath)) ?? new()).OfType<Filter>().DistinctBy(f => f.Url ??= string.Empty).ToList();
                }
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                // The list is written again at the next change, so what can't be read is kept.
                this.Problem = "filters.json can't be read; a copy was kept as filters.json.unreadable";
                try
                {
                    File.Copy(this.ListPath, this.ListPath + ".unreadable", true);
                }
                catch (IOException)
                {
                    this.Problem = "filters.json can't be read";
                }
            }

            if (!this.All.Exists(f => f.IsMine)) this.All.Insert(0, new Filter());
            this.MyLook = Look.Read(this.All.Find(f => f.IsMine)!.SavedLook);
            foreach (var filter in this.All.Where(f => !f.IsMine))
            {
                filter.Switched ??= new Dictionary<string, bool>();
                try
                {
                    // Checked at every start, but not again when the plugin is only reloaded.
                    filter.NextCheck = filter.Checked is { } last ? last + FirstRetry : DateTime.MinValue;
                    filter.Text = File.ReadAllText(this.CopyPath(filter));
                    filter.File = FilterFile.Parse(filter.Text, FilterLink.NameOf(filter.Url));
                    ApplySwitches(filter);
                }
                catch (Exception ex) when (ex is FilterException or IOException or UnauthorizedAccessException)
                {
                    filter.Text = null;
                    filter.NextCheck = DateTime.MinValue;
                }
            }
        }

        // What didn't work out never replaces the copy we have.
        private bool Take(Filter filter, Download got, DateTime now)
        {
            if (got.Error.Length > 0)
            {
                filter.Error = got.Error;
                filter.Failures++;
                var wait = FirstRetry * Math.Pow(2, Math.Min(filter.Failures - 1, 10));
                filter.NextCheck = now + (wait < Interval ? wait : Interval);
                return false;
            }

            filter.Error = string.Empty;
            filter.Failures = 0;
            filter.Checked = now;
            filter.NextCheck = now + Interval;
            var changed = got.File != null && got.Text != filter.Text;
            if (got.File != null) (filter.ETag, filter.Modified) = (got.ETag, got.Modified);
            if (changed)
            {
                (filter.File, filter.Text, filter.Changed) = (got.File, got.Text, now);
                ApplySwitches(filter);
                try
                {
                    Directory.CreateDirectory(Path.Join(this.folder, "filters"));
                    Write(this.CopyPath(filter), got.Text!);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    filter.Error = $"The filter can't be saved: {ex.Message}";
                }
            }

            this.Save();
            return changed;
        }

        private async Task<Download> Get(string url, string? etag, string? modified)
        {
            try
            {
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(this.stop.Token);
                limit.CancelAfter(Timeout);
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                if (etag != null) request.Headers.TryAddWithoutValidation("If-None-Match", etag);
                else if (modified != null) request.Headers.TryAddWithoutValidation("If-Modified-Since", modified);
                using var response = await this.http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.NotModified) return new Download(url);
                if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone) return new Download(url, Error: "There is no file at this link.");
                if (!response.IsSuccessStatusCode) return new Download(url, Error: $"The server answered with error {(int)response.StatusCode}.");

                // Counted while reading: the length a server gives can be missing, or be that of the compressed file.
                using var body = await response.Content.ReadAsStreamAsync(limit.Token).ConfigureAwait(false);
                using var kept = new MemoryStream();
                var buffer = new byte[32 * 1024];
                for (int read; (read = await body.ReadAsync(buffer, limit.Token).ConfigureAwait(false)) > 0;)
                {
                    if (kept.Length + read > MaxBytes) return new Download(url, Error: $"The file is bigger than {MaxBytes / 1024 / 1024} MB.");
                    kept.Write(buffer, 0, read);
                }

                var text = Encoding.UTF8.GetString(kept.ToArray()).TrimStart('\uFEFF');
                var file = FilterFile.Parse(text, FilterLink.NameOf(url));
                string? Header(System.Net.Http.Headers.HttpHeaders headers, string name) => headers.NonValidated.TryGetValues(name, out var values) ? values.ToString() : null;
                return new Download(url, text, file, Header(response.Headers, "ETag"), Header(response.Content.Headers, "Last-Modified"));
            }
            catch (FilterException ex)
            {
                return new Download(url, Error: ex.Message);
            }
            catch (OperationCanceledException)
            {
                return new Download(url, Error: "The server took too long to answer.");
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or ObjectDisposedException)
            {
                return new Download(url, Error: $"The file can't be downloaded: {ex.Message}");
            }
        }
    }
}
