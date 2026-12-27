// <copyright file="ItemHighlightCore.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace ItemHighlight
{
    using System.Globalization;
    using System.Numerics;
    using System.Runtime.InteropServices;
    using ClickableTransparentOverlay.Win32;
    using GameHelper;
    using GameHelper.Plugin;
    using GameHelper.Utils;
    using ImGuiNET;
    using Newtonsoft.Json;

    /// <summary>
    ///     Draws a border around items in the inventory, stash and War Spoils window that match the player's rules.
    ///     It only reads the game and draws; it never clicks or types.
    /// </summary>
    public sealed partial class ItemHighlightCore : PCore<ItemHighlightSettings>
    {
        private static readonly TimeSpan ErrorPause = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan LookInterval = TimeSpan.FromMilliseconds(150);
        private static readonly TimeSpan SaveDelay = TimeSpan.FromSeconds(1);
        private static readonly TimeSpan FileCheckInterval = TimeSpan.FromSeconds(1);

        /// <summary>The inventory must be gone this long to count as closed, so a missed read doesn't close the window.</summary>
        private static readonly TimeSpan ClosedAfter = TimeSpan.FromSeconds(1.5);
        private GameData? data;
        private Task<GameData>? dataTask;
        private Task<List<SeenItem>>? lookTask;
        private List<SeenItem> seen = new();
        private List<Rule> rules = new();
        private DateTime nextLook;
        private DateTime pausedUntil;
        private DateTime inventorySeen;
        private DateTime saveAt = DateTime.MaxValue;
        private DateTime rulesFileTime;
        private DateTime nextFileCheck;
        private bool rulesLoaded;
        private bool windowOpen;

        /// <summary>Opened from the settings: it stays until it is closed, with or without the inventory.</summary>
        private bool windowStays;
        private bool windowToFront;
        private string lastError = string.Empty;

        private string ConfigFolder => Path.Join(this.DllDirectory, "config");

        private string SettingPathname => Path.Join(this.ConfigFolder, "settings.txt");

        private string RulesPathname => Path.Join(this.ConfigFolder, "rules.json");

        /// <inheritdoc />
        public override void OnEnable(bool isGameOpened)
        {
            if (File.Exists(this.SettingPathname))
            {
                this.Settings = JsonConvert.DeserializeObject<ItemHighlightSettings>(File.ReadAllText(this.SettingPathname)) ?? new ItemHighlightSettings();
            }

            this.lastError = string.Empty;
            this.pausedUntil = DateTime.MinValue;
            this.dataTask = Task.Run(GameData.LoadBuiltIn);
            this.filters?.Dispose();
            this.filters = new FilterStore(this.ConfigFolder);
        }

        /// <inheritdoc />
        public override void OnDisable()
        {
            this.SaveRules();
            this.filters?.Dispose();
            this.filters = null;
            this.rulesLoaded = false;
            this.rules = new List<Rule>();
            this.selected = null;
            this.seen = new List<SeenItem>();
            this.data = null;
            this.dataTask = null;
            this.lookTask = null;
            this.windowOpen = false;
            this.windowStays = false;
            this.UnloadIcons();
            this.ranges.Clear();
        }

        /// <inheritdoc />
        public override void SaveSettings()
        {
            Directory.CreateDirectory(this.ConfigFolder);
            File.WriteAllText(this.SettingPathname, JsonConvert.SerializeObject(this.Settings, Formatting.Indented));
            this.SaveRules();
        }

        /// <inheritdoc />
        public override void DrawSettings()
        {
            ImGui.TextWrapped(this.T("plugin.description", string.Empty));

            // Nothing is loaded, and nothing drawn, while the plugin is switched off.
            ImGui.BeginDisabled(this.dataTask == null);
            if (ImGui.Button(this.PluginText.Label("settings.open", "Open rules and filters", "OpenRules"))) this.windowOpen = this.windowStays = this.windowToFront = true;
            ImGui.EndDisabled();
            ImGui.Checkbox(this.PluginText.Label("settings.inventory", "Mark items in the inventory and equipment", "Inventory"), ref this.Settings.MarkInventory);
            ImGui.Checkbox(this.PluginText.Label("settings.stash", "Mark items in the stash", "Stash"), ref this.Settings.MarkStash);
            ImGui.Checkbox(this.PluginText.Label("settings.war_spoils", "Mark items in the War Spoils window", "WarSpoils"), ref this.Settings.MarkWarSpoils);
            ImGui.Checkbox(this.PluginText.Label("settings.keep_tooltip_clear", "Keep the game's tooltip clear (marks under it are hidden)", "KeepTooltipClear"), ref this.Settings.KeepTooltipClear);
            ImGui.Checkbox(this.PluginText.Label("settings.show_descriptions", "Show the rule's description in the game's tooltip", "ShowDescriptions"), ref this.Settings.ShowDescriptions);
            ImGui.Checkbox(this.PluginText.Label("settings.show_button", "Show the Highlight button next to the inventory", "ShowButton"), ref this.Settings.ShowButton);
            ImGui.SliderFloat(this.PluginText.Label("settings.text_scale", "Text size in the rules window", "TextScale"), ref this.Settings.TextScale, 0.6f, 1.2f, "%.2f");
            ImGui.Checkbox(this.PluginText.Label("settings.use_new_rule_key", "Make a rule from the hovered item with a key", "UseNewRuleKey"), ref this.Settings.UseNewRuleKey);
            if (this.Settings.UseNewRuleKey) ImGuiHelper.NonContinuousEnumComboBox(this.PluginText.Label("settings.new_rule_key", "Key", "NewRuleKey"), ref this.Settings.NewRuleKey);
            if (this.lastError.Length > 0) ImGui.TextWrapped($"Last error: {Escape(this.lastError)}");
        }

        /// <inheritdoc />
        public override void DrawUI()
        {
            var now = DateTime.UtcNow;
            if (now < this.pausedUntil) return;
            bool inventoryOpen;
            try
            {
                if (!this.Load()) return;
                if (now >= this.saveAt) this.SaveRules();
                this.ReloadChangedRules(now);
                this.TickFilters(now);
                this.LoadIcons();
                if (!IsGameOrOverlayFocused())
                {
                    // Coming back soon counts as the inventory having stayed open, so the window is still there.
                    this.inventorySeen = now;
                    return;
                }

                inventoryOpen = this.LookForItems(now);
                this.FindTooltip();
                this.DrawMarks();
                this.DrawDescription();
            }
            catch (Exception ex)
            {
                // Never let a layout change break the overlay: pause this plugin and log once.
                this.lastError = ex.Message;
                this.pausedUntil = now + ErrorPause;
                this.lookTask = null;
                this.seen = new List<SeenItem>();
                Console.WriteLine($"[ItemHighlight] paused for {ErrorPause.TotalSeconds:0} s after an error: {ex}");
                return;
            }

            // Outside the try: an exception halfway would leave ImGui's window stack unbalanced anyway.
            this.windowStays &= this.windowOpen;
            if (!inventoryOpen)
            {
                if (this.windowStays) this.DrawWindow();
                return;
            }

            // As with the exchange's windows: every time the inventory opens, the window starts as a button.
            if (now - this.inventorySeen > ClosedAfter && !this.windowStays) this.windowOpen = false;
            this.inventorySeen = now;
            if (this.Settings.UseNewRuleKey && Utils.IsKeyPressedAndNotTimeout(this.Settings.NewRuleKey, 300) && this.Hovered() is { } hovered)
            {
                // On top: an older rule could otherwise match the item first.
                this.selected = RuleSet.FromItem(hovered.Item, this.data!);
                this.rules.Insert(0, this.selected);
                this.windowOpen = true;
                this.Changed();
            }

            if (this.windowOpen) this.DrawWindow();
            else if (this.Settings.ShowButton) this.DrawButton();
        }

        /// <summary>The overlay counts too: clicking one of its windows takes the focus from the game.</summary>
        private static bool IsGameOrOverlayFocused()
        {
            if (Core.Process.Foreground) return true;
            _ = GetWindowThreadProcessId(GetForegroundWindow(), out var pid);
            return pid == (uint)Environment.ProcessId;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

        private static string Escape(string text) => text.Replace("%", "%%", StringComparison.Ordinal);

        private static Vector3 ParseColor(string color)
        {
            if (color.Length != 7 || color[0] != '#' || !int.TryParse(color.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb)) return Vector3.One;
            return new Vector3((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255) / 255f;
        }

        private string T(string key, string fallback) => this.PluginText.T(key, fallback);

        private void Changed()
        {
            this.saveAt = DateTime.UtcNow + SaveDelay;
            this.matchedItems = null;
        }

        private bool Load()
        {
            if (this.data == null)
            {
                if (this.dataTask is not { IsCompleted: true } done) return false;
                this.data = done.GetAwaiter().GetResult();
            }

            if (this.rulesLoaded) return true;
            this.rulesFileTime = File.GetLastWriteTimeUtc(this.RulesPathname);
            if (!File.Exists(this.RulesPathname))
            {
                this.rules = RuleSet.Starter(this.data);
                this.Changed();
            }
            else if (RuleSet.FromText(File.ReadAllText(this.RulesPathname)) is { } read)
            {
                this.rules = read;
            }
            else
            {
                // Keep what can't be read, so that a typo made by hand doesn't cost the rules.
                File.Copy(this.RulesPathname, $"{this.RulesPathname}.unreadable", true);
                this.lastError = "rules.json can't be read; a copy was kept as rules.json.unreadable";
            }

            this.rulesLoaded = true;
            this.selected = this.rules.FirstOrDefault();
            return true;
        }

        private void SaveRules()
        {
            // Only after a change, so that editing rules.json by hand survives a reload of the plugin.
            if (!this.rulesLoaded || this.saveAt == DateTime.MaxValue) return;
            this.saveAt = DateTime.MaxValue;
            Directory.CreateDirectory(this.ConfigFolder);
            var temporary = $"{this.RulesPathname}.new";
            File.WriteAllText(temporary, RuleSet.ToText(this.rules));
            File.Move(temporary, this.RulesPathname, true);
            this.rulesFileTime = File.GetLastWriteTimeUtc(this.RulesPathname);
        }

        /// <summary>Takes over a rules.json that something else wrote. Changes made in the window go first.</summary>
        private void ReloadChangedRules(DateTime now)
        {
            if (now < this.nextFileCheck || this.saveAt != DateTime.MaxValue) return;
            this.nextFileCheck = now + FileCheckInterval;
            if (this.Import()) return;
            if (!File.Exists(this.RulesPathname)) return;
            var written = File.GetLastWriteTimeUtc(this.RulesPathname);
            if (written == this.rulesFileTime) return;
            string text;
            try
            {
                text = File.ReadAllText(this.RulesPathname);
            }
            catch (IOException)
            {
                // Still being written; the next check reads it.
                return;
            }

            this.rulesFileTime = written;
            if (RuleSet.FromText(text) is not { } read)
            {
                this.lastError = "rules.json was changed but can't be read; the rules from before are still used";
                return;
            }

            this.lastError = string.Empty;
            var index = this.selected == null ? 0 : Math.Max(0, this.rules.IndexOf(this.selected));
            this.rules = read;
            if (this.selected != null && this.filters?.SourceOf(this.selected) != null) return;
            this.selected = read.Count == 0 ? null : read[Math.Min(index, read.Count - 1)];
        }

        /// <summary>
        ///     Works in import.json, which a program wrote, and renames it. In its own file it can't cost the other rules:
        ///     only its own group is replaced.
        /// </summary>
        private bool Import()
        {
            var path = Path.Join(this.ConfigFolder, "import.json");
            if (!File.Exists(path)) return false;
            string text;
            try
            {
                text = File.ReadAllText(path);
                File.Move(path, Path.Join(this.ConfigFolder, "import.done.json"), true);
            }
            catch (IOException)
            {
                return false;
            }

            if (RuleSet.WithImport(this.rules, text) is not { } read)
            {
                this.lastError = "import.json can't be read; the rules were not changed";
                return false;
            }

            if (File.Exists(this.RulesPathname)) File.Copy(this.RulesPathname, $"{this.RulesPathname}.before-import", true);
            this.lastError = string.Empty;
            this.rules = read;
            this.selected = read[0];
            this.Changed();
            return true;
        }

        // Returns whether the inventory is open. The reading itself runs in the background: a full tab takes
        // longer than a frame.
        private bool LookForItems(DateTime now)
        {
            var gameUi = Core.States.InGameStateObject.GameUi;
            var left = gameUi.Address != IntPtr.Zero && this.Settings.MarkStash && gameUi.LeftPanel.IsVisible;
            var inventoryOpen = gameUi.Address != IntPtr.Zero && gameUi.RightPanel.IsVisible;
            var right = inventoryOpen && this.Settings.MarkInventory;

            // The game's window for choosing items; core only knows it on the mouse and keyboard HUD.
            var choice = gameUi.GenericItemContainer;
            var spoils = gameUi.Address != IntPtr.Zero && this.Settings.MarkWarSpoils && choice.Address != IntPtr.Zero && choice.IsVisible;
            if (this.lookTask is { IsCompleted: true } done)
            {
                this.lookTask = null;
                this.seen = done.GetAwaiter().GetResult();
            }

            if (inventoryOpen) this.panelEdge = gameUi.RightPanel.Position;
            if (!left && !right && !spoils)
            {
                this.seen = new List<SeenItem>();
                this.nextLook = now;
                return inventoryOpen;
            }

            if (this.lookTask != null || now < this.nextLook) return inventoryOpen;
            this.nextLook = now + LookInterval;
            var panels = new List<(IntPtr Address, Vector2 Position, Vector2 Size)>();
            if (left) panels.Add((gameUi.LeftPanel.Address, gameUi.LeftPanel.Position, gameUi.LeftPanel.Size));
            if (right) panels.Add((gameUi.RightPanel.Address, gameUi.RightPanel.Position, gameUi.RightPanel.Size));
            if (spoils) panels.Add((choice.Address, choice.Position, choice.Size));
            var list = this.data!;
            this.lookTask = Task.Run(() => panels.SelectMany(p => PanelReader.Read(p.Address, p.Position, p.Size, list)).ToList());
            return inventoryOpen;
        }

        private SeenItem? Hovered()
        {
            var io = ImGui.GetIO();
            if (io.WantCaptureMouse) return null;
            var mouse = io.MousePos;
            return this.seen.FirstOrDefault(s =>
                mouse.X >= s.Position.X && mouse.X < s.Position.X + s.Size.X && mouse.Y >= s.Position.Y && mouse.Y < s.Position.Y + s.Size.Y);
        }
    }
}
