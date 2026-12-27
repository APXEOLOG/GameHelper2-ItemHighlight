// Filters: reading files, links, downloads and updates against a small server on this computer.
// Run in this folder: dotnet run -c Release -- filters [link to a real filter ...]
using System.Net;
using System.Text;
using ItemHighlight;

internal static class FilterTests
{
    private static int bad;

    private static void Check(string what, object? got, object? want)
    {
        var ok = Equals(got, want);
        if (!ok) bad++;
        Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}: {got ?? "-"}{(ok ? string.Empty : $" (wanted {want ?? "-"})")}");
    }

    private static string Try<T>(Func<T> what)
    {
        try { return what()?.ToString() ?? "-"; }
        catch (FilterException ex) { return "! " + ex.Message; }
    }

    private static void Wait(FilterStore store, Func<bool> until, DateTime? now = null)
    {
        for (var i = 0; i < 600 && !until(); i++) { store.Tick(now ?? DateTime.UtcNow); Thread.Sleep(10); }
    }

    public static int Run(string[] links)
    {
        // Reading.
        const string stone = "\"items\":[{\"id\":\"class:Map\"}]";
        string File_(string rules, string head = "\"format\":1,\"name\":\"Test\",\"author\":\"Me\",") => $"{{{head}\"rules\":[{rules}]}}";
        FilterFile Read(string text) => FilterFile.Parse(text, "fallback");
        string Rules(string text) => Try(() => { var f = Read(text); return $"{f.Name}/{f.Author} {f.Rules.Count}+{f.Skipped}"; });
        Check("a filter", Rules(File_($"{{\"name\":\"a\",{stone}}}")), "Test/Me 1+0");
        Check("a plain list", Rules($"[{{\"name\":\"a\",{stone}}}]"), "fallback/ 1+0");
        Check("unknown condition", Rules(File_($"{{\"name\":\"a\",{stone}}},{{\"name\":\"b\",{stone},\"minQuality\":20}}")), "Test/Me 1+1");
        Check("unknown need", Rules(File_($"{{{stone}}},{{{stone},\"mods\":[{{\"mod\":\"X\",\"need\":\"Never\"}}]}}")), "Test/Me 1+1");
        Check("need as a wrong number", Rules(File_($"{{{stone}}},{{{stone},\"mods\":[{{\"mod\":\"X\",\"need\":9}}]}}")), "Test/Me 1+1");
        Check("unknown field of a mod", Rules(File_($"{{{stone}}},{{{stone},\"mods\":[{{\"mod\":\"X\",\"max\":[3]}}]}}")), "Test/Me 1+1");
        Check("mod without an id", Rules(File_($"{{{stone}}},{{{stone},\"mods\":[{{\"text\":\"X\"}}]}}")), "Test/Me 1+1");
        Check("unknown orb", Rules(File_($"{{{stone}}},{{{stone},\"icon\":\"divine\"}}")), "Test/Me 1+1");
        Check("unknown total", Rules(File_($"{{{stone}}},{{{stone},\"totals\":{{\"gold\":5}}}}")), "Test/Me 1+1");
        Check("things that aren't rules", Rules(File_($"{{{stone}}},5,null,\"x\",[],{{}}")), "Test/Me 1+5");
        Check("nothing usable", Rules(File_("{\"new\":1}")), "! None of the filter's rules work with this version of the plugin.");
        Check("newer format", Rules(File_($"{{{stone}}}", "\"format\":2,")), "! The filter needs a newer version of this plugin.");
        Check("no rules", Rules("{\"name\":\"x\"}"), "! The file has no rules."); Check("empty list", Rules("[]"), "! The file has no rules.");
        Check("web page", Rules("<!DOCTYPE html><html>"), "! The link leads to a web page, not to a filter file.");
        Check("cut off", Rules(File_($"{{{stone}}}")[..^3]).StartsWith("! The file can't be read"), true); Check("empty file", Rules(string.Empty).StartsWith("! "), true);
        Check("something behind it", Rules(File_($"{{{stone}}}") + "{}").StartsWith("! "), true);
        Check("very deep", Rules(string.Concat(Enumerable.Repeat("[", 5000))).StartsWith("! The file can't be read"), true);
        var odd = Read(File_($"{{\"name\":\"a\\nb\",{stone},\"label\":\"{new string('x', 500)}\"}}", "\"name\":\"T\",\"updated\":\"2026-12-27T10:00:00Z\",\"author\":7,"));
        Check("long and odd texts", $"{odd.Rules[0].Name}|{odd.Rules[0].Label.Length}|{odd.Author}|{odd.Updated}", "a b|16||2026-12-27T10:00:00Z");
        Check("shared rules can be read", Rules(FilterFile.ToText("Mine", "Me", DateTime.Now, new Look(), odd.Rules)), "Mine/Me 1+0");

        string Looks(string look) { var l = Read(File_($"{{{stone}}}", look.Length == 0 ? "" : $"\"look\":{look},")).Look; return FormattableString.Invariant($"{l.Border} {l.Thickness} {l.Inset} {l.TextSize} {l.OrbSize}"); }
        Check("no look", Looks(""), "Line 1.5 5 0.8 0.42"); Check("a look", Looks("{\"border\":\"Dotted\",\"thickness\":3,\"inset\":0,\"textSize\":1.2,\"orbSize\":0.5}"), "Dotted 3 0 1.2 0.5");
        Check("odd look", Looks("{\"border\":\"Wavy\",\"thickness\":900,\"inset\":-4,\"textSize\":\"big\",\"orbSize\":NaN,\"glow\":1}"), "Line 6 0 0.8 0.42"); Check("look isn't an object", Looks("[1]"), "Line 1.5 5 0.8 0.42"); Check("border as a number", Looks("{\"border\":2}"), "Line 1.5 5 0.8 0.42");
        var sharedLook = Read(FilterFile.ToText("a", "b", DateTime.Now, new Look { Border = ItemHighlight.BorderStyle.Corners, Thickness = 2.5f }, odd.Rules)).Look; Check("look is shared", $"{sharedLook.Border} {sharedLook.Thickness * 10}", "Corners 25");

        // Links.
        const string sha = "0123456789abcdef0123456789abcdef01234567";
        foreach (var (link, want) in new[]
        {
            ("https://github.com/a/b/blob/main/x/y.json", "https://raw.githubusercontent.com/a/b/main/x/y.json"), ("github.com/a/b/raw/main/y.json?x=1#L5", "https://raw.githubusercontent.com/a/b/main/y.json"),
            (" https://raw.githubusercontent.com/a/b/main/y.json ", "https://raw.githubusercontent.com/a/b/main/y.json"), ("https://gist.github.com/a/123", "https://gist.githubusercontent.com/a/123/raw"),
            ($"https://gist.githubusercontent.com/a/123/raw/{sha}/f.json", "https://gist.githubusercontent.com/a/123/raw/f.json"), ("https://example.com/f.json?v=2#x", "https://example.com/f.json?v=2"),
            ("https://github.com/a/b", "! Open the filter file on GitHub and copy the link to that page."), ("http://example.com/f.json", "! The link has to start with https://"), ("file:///c:/x.json", "! That isn't a link."),
            ("https://me:secret@example.com/f", "! The link must not hold a user name or password."), ("hello world", "! That isn't a link."),
        }) Check(link, Try(() => FilterLink.Resolve(link)), want);
        Check("link to one version", FilterLink.IsFixed($"https://raw.githubusercontent.com/a/b/{sha}/y.json"), true); Check("link to a branch", FilterLink.IsFixed("https://raw.githubusercontent.com/a/b/main/y.json"), false);

        // Downloads.
        var folder = Path.Join(Path.GetTempPath(), "ih-filters-" + Guid.NewGuid().ToString("N")); var body = string.Empty; string? etag = "\"1\"", modified = null; var status = 200; var asked = new List<string>();
        using var server = new HttpListener(); var port = 18743; server.Prefixes.Add($"http://127.0.0.1:{port}/"); server.Start();
        _ = Task.Run(async () =>
        {
            while (server.IsListening)
            {
                HttpListenerContext c;
                try { c = await server.GetContextAsync(); } catch (Exception) { return; }
                var known = c.Request.Headers["If-None-Match"]; var since = c.Request.Headers["If-Modified-Since"];
                lock (asked) asked.Add($"{known ?? since ?? "all"}|{c.Request.UserAgent}");
                try
                {
                    if (c.Request.Url!.AbsolutePath == "/slow") { await Task.Delay(1500); }
                    var same = (known != null && known == etag) || (since != null && since == modified);
                    c.Response.StatusCode = status != 200 ? status : same ? 304 : 200;
                    if (etag != null) c.Response.Headers["ETag"] = etag; if (modified != null) c.Response.Headers["Last-Modified"] = modified;
                    if (c.Response.StatusCode == 200)
                    {
                        if (c.Request.Url.AbsolutePath == "/huge") { c.Response.SendChunked = true; for (var i = 0; i < 100; i++) await c.Response.OutputStream.WriteAsync(new byte[100_000]); }
                        else await c.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(body));
                    }

                    c.Response.Close();
                }
                catch (Exception) { }
            }
        });
        var url = $"http://127.0.0.1:{port}/f.json"; var now = DateTime.UtcNow; string Last() { lock (asked) return asked[^1]; }
        string Priced(int price, string more = "") => File_($"{{\"name\":\"{price} c\",{stone},\"totals\":{{\"iir\":40}},\"label\":\"{price}\"}},{{\"name\":\"low\",{stone},\"rarities\":[2]}}{more}");
        var mine = RuleSet.FromText($"[{{\"name\":\"mine\",{stone}}}]")!; string Order(FilterStore s) => string.Join(",", s.Active(mine).Select(r => r.Name + (r.Enabled ? string.Empty : "(off)")));
        body = "﻿" + Priced(10);
        var store = new FilterStore(folder); Check("starts with only my rules", Order(store), "mine");
        store.LookUp(url); Wait(store, () => store.Found != null); Check("looked up, not used yet", $"{store.Found!.File?.Name} {Order(store)}", "Test mine");
        store.Subscribe(now); var f1 = store.All[1]; Check("subscribed, mine first", Order(store), "mine,10 c,low"); Check("server isn't told who asks", Last(), "all|");
        store.LookUp(url); Check("not twice", store.Found!.Error, "You already have this filter."); store.Forget();
        store.Tick(now); Check("not asked again at once", store.IsChecking(f1), false);
        store.Move(f1, -1); Check("order changed", Order(store), "10 c,low,mine"); store.Switch(f1, f1.File!.Rules.Take(1), false); Check("switched off", Order(store), "10 c(off),low,mine");
        void Again(string what, string wantAsked, string wantOrder, string wantError = "") { now += TimeSpan.FromMinutes(61); store.Tick(now); Wait(store, () => !store.IsChecking(f1), now); Check(what, $"{Last().Split('|')[0]} {Order(store)} {f1.Error}", $"{wantAsked} {wantOrder} {wantError}"); }
        var changed = f1.Changed; Again("same, by its tag", "\"1\"", "10 c(off),low,mine"); Check("time of the last change stays", f1.Changed, changed);
        etag = "\"2\""; body = Priced(25); Again("new price, still switched off", "\"1\"", "25 c(off),low,mine");
        body = "{ broken"; etag = "\"3\""; now += TimeSpan.FromMinutes(61); store.Tick(now); Wait(store, () => !store.IsChecking(f1), now); Check("broken file: the last one stays", $"{Order(store)} {f1.Error.StartsWith("The file can't be read")}", "25 c(off),low,mine True");
        Again("still broken: asked for again", "\"2\"", "25 c(off),low,mine", f1.Error);
        status = 404; Again("gone", "\"2\"", "25 c(off),low,mine", "There is no file at this link."); status = 500; Again("server error", "\"2\"", "25 c(off),low,mine", "The server answered with error 500."); Check("tries again sooner", (f1.NextCheck - now).TotalMinutes, 40.0);
        status = 200; body = Priced(30, $",{{\"name\":\"new\",{stone},\"rarities\":[1]}}"); etag = null; Again("fixed; no tag", "\"2\"", "30 c(off),low,new,mine"); changed = f1.Changed;
        Again("no tag: compared by content", "all", "30 c(off),low,new,mine"); Check("same content isn't a change", f1.Changed, changed);
        modified = "Sun, 27 Dec 2026 10:00:00 GMT"; Again("date learned", "all", "30 c(off),low,new,mine"); Again("same, by its date", modified, "30 c(off),low,new,mine");
        string Grouped(params string[] names) => File_(string.Join(",", names.Select((n, i) => $"{{\"name\":\"{n}\",\"group\":\"{n[..1]}\",{stone},\"minUses\":{i + 1}}}")));
        body = Grouped("a1", "a2", "b1"); Again("same date: not asked for the content", modified!, "30 c(off),low,new,mine"); modified = "Sun, 27 Dec 2026 11:00:00 GMT"; Again("groups arrive", "Sun, 27 Dec 2026 10:00:00 GMT", "a1,a2,b1,mine");
        store.SwitchGroup(f1, "a", false); body = Grouped("a1", "a2", "b1", "a9", "b9"); modified = "Sun, 27 Dec 2026 12:00:00 GMT"; Again("new rule of a group that is off", "Sun, 27 Dec 2026 11:00:00 GMT", "a1(off),a2(off),b1,a9(off),b9,mine");
        store.Switch(f1, f1.File!.Rules.Take(1), true); Check("one rule on in it", Order(store), "a1,a2(off),b1,a9(off),b9,mine"); store.SwitchGroup(f1, "a", true); Check("group on again", Order(store), "a1,a2,b1,a9,b9,mine");
        body = Priced(30, $",{{\"name\":\"new\",{stone},\"rarities\":[1]}}"); modified = "Sun, 27 Dec 2026 13:00:00 GMT"; Again("back", "Sun, 27 Dec 2026 12:00:00 GMT", "30 c(off),low,new,mine");
        store.MyLook.Thickness = 4; f1.UseMyLook = true; store.Save();
        store.Dispose(); lock (asked) asked.Clear();

        // Starting again, first with the server gone.
        status = 503; store = new FilterStore(folder); f1 = store.All[0]; Check("after a restart", Order(store), "30 c(off),low,new,mine"); Check("my look is kept", $"{store.MyLook.Thickness} {f1.UseMyLook}", "4 True"); now += TimeSpan.FromMinutes(10); store.Tick(now); Wait(store, () => !store.IsChecking(f1), now); Check("works without the server", $"{Order(store)} {f1.Error}", "30 c(off),low,new,mine The server answered with error 503.");
        f1.Enabled = false; Check("filter off", Order(store), "mine"); int count; lock (asked) count = asked.Count; store.Tick(now + TimeSpan.FromDays(2)); Thread.Sleep(100); lock (asked) Check("not downloaded while off", asked.Count, count); store.Save(); store.Dispose();
        status = 200; foreach (var copy in Directory.GetFiles(Path.Join(folder, "filters"))) File.Delete(copy); store = new FilterStore(folder); f1 = store.All[0]; Check("still off", f1.Enabled, false); f1.Enabled = true; store.Tick(DateTime.UtcNow); Wait(store, () => !store.IsChecking(f1)); Check("lost copy is downloaded whole", $"{Last().Split('|')[0]} {Order(store)}", "all 30 c(off),low,new,mine");
        store.LookUp($"http://127.0.0.1:{port}/huge"); Wait(store, () => store.Found != null); Check("huge file", store.Found?.Error, "The file is bigger than 4 MB."); store.LookUp("http://127.0.0.1:1/x"); Wait(store, () => store.Found != null); Check("no server", store.Found?.Error.StartsWith("The file can't be downloaded"), true);
        store.Check(f1); store.Remove(f1); Wait(store, () => !store.IsChecking(f1)); Check("removed while being checked", $"{Order(store)} {store.All.Count} {Directory.GetFiles(Path.Join(folder, "filters")).Length}", "mine 1 0");
        store.LookUp($"http://127.0.0.1:{port}/slow"); store.Dispose(); Thread.Sleep(200); Check("closed while downloading", store.LookingUp, true);
        File.WriteAllText(Path.Join(folder, "filters.json"), "{ oops"); store = new FilterStore(folder); Check("broken list", $"{Order(store)} {File.Exists(Path.Join(folder, "filters.json.unreadable"))} {store.Problem.Length > 0}", "mine True True");
        File.WriteAllText(Path.Join(folder, "filters.json"), "[{\"url\":\"\"},null,{\"url\":null},{\"url\":\"https://e.com/a\",\"on\":false,\"switched\":null}]"); store = new FilterStore(folder); Check("odd list", $"{store.All.Count} {store.All[1].Title}", "2 a");
        server.Stop(); Directory.Delete(folder, true);

        // The real thing, if asked for.
        foreach (var link in links)
        {
            var live = new FilterStore(folder); live.LookUp(link); Wait(live, () => live.Found != null); Console.WriteLine($"{link}\n   {live.Found?.Error}{live.Found?.File?.Name} by {live.Found?.File?.Author}, {live.Found?.File?.Rules.Count} rules, {live.Found?.File?.Skipped} skipped, tag {live.Found?.ETag}");
            Check("downloaded", live.Found?.File != null, true); if (live.Found?.File == null) continue;
            live.Subscribe(now); var f = live.All[1]; var tag = f.ETag; live.Check(f); Wait(live, () => !live.IsChecking(f)); Check("asked again", $"{f.Error}{f.ETag == tag}", "True"); live.Dispose(); Directory.Delete(folder, true);
        }

        Console.WriteLine(bad == 0 ? "ALL PASSED" : $"{bad} FAILED");
        return bad;
    }
}
