using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace Tezgah
{
    public class Row
    {
        public Entry Entry { get; private set; }
        public bool Compact { get; private set; }
        public string Name { get { return Entry.Name; } }
        public string Target { get { return Entry.Target; } }
        public string Marker { get { return Entry.Favorite ? "Favori" : ""; } }
        public string Icon
        {
            get
            {
                switch (Entry.Kind)
                {
                    case "Program": return "M1,2 H15 V13 H1 Z M1,5 H15";
                    case "Bağlantı": return "M6,10 L10,6 M8,4 L10,2 Q12,0 14,2 Q16,4 14,6 L12,8 M4,8 L2,10 Q0,12 2,14 Q4,16 6,14 L8,12";
                    case "Dosya": return "M3,1 H10 L14,5 V15 H3 Z M10,1 V5 H14";
                    default: return "M1,3 H6 L8,5 H15 V13 H1 Z";
                }
            }
        }

        public Row(Entry entry, bool compact)
        {
            Entry = entry;
            Compact = compact;
        }
    }

    public class TezgahWindow
    {
        readonly Window window;
        readonly string file;
        Profile profile;
        readonly ListBox filters;
        readonly ListBox groups;
        readonly ListBox entries;
        readonly TextBox search;
        readonly Button launch;
        readonly Button pin;
        readonly StackPanel targets;
        List<Entry> discovered = new List<Entry>();
        bool synchronizing;
        int scanVersion;

        static readonly string[] Filters = { "Tüm kayıtlar", "Favoriler", "Son açılanlar", "Projeler", "Programlar", "Diğer hedefler" };

        [STAThread]
        public static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--self-check") return SelfCheck.Run(args[1]);

            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Tezgah");
            string mutexName = @"Local\Tezgah.Profile";
            if (args.Length == 1 && args[0] == "--qa")
            {
                root = Path.Combine(Path.GetTempPath(), "Tezgah-GUI-Dogrulama");
                mutexName += ".QA";
            }
            using (var mutex = new Mutex(false, mutexName))
            {
                try
                {
                    if (!mutex.WaitOne(0))
                    {
                        MessageBox.Show("Proje Rampası zaten açık.", "Proje Rampası");
                        return 1;
                    }
                }
                catch (AbandonedMutexException) { }
                try
                {
                    var app = new Application();
                    var view = new TezgahWindow(Path.Combine(root, "profil.json"));
                    return app.Run(view.window);
                }
                catch (Exception error)
                {
                    MessageBox.Show(error.Message + "\n\n" + root, "Proje Rampası açılamadı",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    return 1;
                }
                finally { mutex.ReleaseMutex(); }
            }
        }

        TezgahWindow(string file)
        {
            this.file = file;
            profile = Launcher.Load(file);
            ApplyTheme();
            using (var stream = typeof(TezgahWindow).Assembly.GetManifestResourceStream("Main.xaml"))
                window = (Window)XamlReader.Load(stream);
            using (var stream = typeof(TezgahWindow).Assembly.GetManifestResourceStream("Tezgah.ico"))
                window.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(stream,
                    System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);

            filters = Get<ListBox>("Filters");
            groups = Get<ListBox>("Groups");
            entries = Get<ListBox>("Entries");
            search = Get<TextBox>("Search");
            launch = Get<Button>("LaunchButton");
            pin = Get<Button>("PinButton");
            targets = Get<StackPanel>("Targets");

            filters.ItemsSource = Filters;
            filters.SelectedIndex = 0;
            filters.SelectionChanged += (sender, args) => ChangeFilter(groups, filters);
            groups.SelectionChanged += (sender, args) => ChangeFilter(filters, groups);
            entries.SelectionChanged += (sender, args) => UpdateDetails();
            entries.MouseDoubleClick += (sender, args) =>
            {
                var source = args.OriginalSource as DependencyObject;
                if (source != null && ItemsControl.ContainerFromElement(entries, source) != null)
                    LaunchSelected();
            };
            entries.PreviewKeyDown += (sender, args) =>
            {
                if (args.Key == Key.Enter)
                {
                    LaunchSelected();
                    args.Handled = true;
                }
            };
            search.TextChanged += (sender, args) =>
            {
                Get<TextBlock>("Placeholder").Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                UpdateRows();
            };
            Get<Button>("AddButton").Click += (sender, args) => Edit(null);
            Get<Button>("RefreshButton").Click += async (sender, args) => await Scan();
            Get<Button>("SettingsButton").Click += async (sender, args) => await Settings();
            Get<Button>("EditButton").Click += (sender, args) => { if (Selected != null) Edit(Selected); };
            Get<Button>("RemoveButton").Click += (sender, args) => Remove();
            pin.Click += (sender, args) => ToggleFavorite();
            launch.Click += (sender, args) => LaunchSelected();
            window.PreviewKeyDown += (sender, args) =>
            {
                if (Keyboard.Modifiers == ModifierKeys.Control && args.Key == Key.F)
                {
                    search.Focus();
                    search.SelectAll();
                    args.Handled = true;
                }
                if (Keyboard.Modifiers == ModifierKeys.Control && args.Key == Key.N)
                {
                    Edit(null);
                    args.Handled = true;
                }
            };
            window.Loaded += async (sender, args) => await Scan();
            UpdateRows();
        }

        T Get<T>(string name) where T : class { return (T)window.FindName(name); }

        Entry Selected
        {
            get { return entries.SelectedItem is Row ? ((Row)entries.SelectedItem).Entry : null; }
        }

        void ChangeFilter(ListBox other, ListBox current)
        {
            if (synchronizing || current.SelectedItem == null) return;
            synchronizing = true;
            other.UnselectAll();
            synchronizing = false;
            UpdateRows();
        }

        public static Brush BrushFor(string key)
        {
            return (Brush)Application.Current.Resources[key];
        }

        void ApplyTheme()
        {
            bool light = profile.Theme == "Açık" ||
                (profile.Theme == "Sistem" && Equals(Microsoft.Win32.Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme", 1), 1));
            string[] keys = { "Main", "Surface", "Side", "Control", "Field", "Line", "Ink", "Muted", "Selection", "SelectionLine" };
            string[] values = light
                ? new[] { "#F4F2ED", "#FCFAF6", "#EFEBE3", "#F2EDE4", "#FBF8F2", "#CFC8BC", "#26231F", "#60574B", "#EEE2CC", "#B89765" }
                : new[] { "#1D201E", "#222623", "#191C1A", "#2B302C", "#151816", "#3C433D", "#F1EFE6", "#ABB3A8", "#35382E", "#6B6B4D" };
            for (int i = 0; i < keys.Length; i++) SetColor(keys[i], values[i]);
            SetColor("Accent", profile.Accent == "Adaçayı" ? "#9ED5AE" : profile.Accent == "Mavi" ? "#A4C9F5" : "#F2BD77");
            SetColor("OnAccent", "#241E16");
            SetColor("AccentText", light
                ? (profile.Accent == "Adaçayı" ? "#285D3A" : profile.Accent == "Mavi" ? "#315C8A" : "#755020")
                : profile.Accent == "Adaçayı" ? "#9ED5AE" : profile.Accent == "Mavi" ? "#A4C9F5" : "#F2BD77");
        }

        static void SetColor(string key, string color)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            brush.Freeze();
            Application.Current.Resources[key] = brush;
        }

        async Task Scan()
        {
            int version = ++scanVersion;
            var roots = profile.Roots.ToArray();
            var warnings = new List<string>();
            var refresh = Get<Button>("RefreshButton");
            refresh.IsEnabled = false;
            SetStatus("Proje klasörleri taranıyor…");
            bool enabled = profile.Discover;
            try
            {
                var found = enabled ? await Task.Run(() => Launcher.Discover(roots, warnings)) : new List<Entry>();
                if (version != scanVersion) return;
                discovered = found;
                UpdateRows();
                SetStatus(enabled ? found.Count + " proje bulundu" +
                    (warnings.Count == 0 ? "" : " · " + string.Join(" ", warnings)) : "Otomatik proje keşfi kapalı");
            }
            catch (Exception error)
            {
                if (version == scanVersion) SetStatus("Proje keşfi tamamlanamadı · " + error.Message);
            }
            finally
            {
                if (version == scanVersion) refresh.IsEnabled = true;
            }
        }

        IEnumerable<Entry> Catalog()
        {
            var saved = new HashSet<string>(profile.Entries.Select(item => item.Id), StringComparer.OrdinalIgnoreCase);
            var hidden = new HashSet<string>(profile.Hidden, StringComparer.OrdinalIgnoreCase);
            var savedProjectPaths = new HashSet<string>(profile.Entries.Where(item => item.Kind == "Proje")
                .Select(item => item.Target), StringComparer.OrdinalIgnoreCase);
            return profile.Entries.Concat(discovered.Where(item =>
                !saved.Contains(item.Id) && !hidden.Contains(item.Id) && !savedProjectPaths.Contains(item.Target)));
        }

        void UpdateRows(string preferredId = null)
        {
            string id = preferredId ?? (Selected == null ? null : Selected.Id);
            string group = groups.SelectedItem as string;
            var catalog = Catalog().ToList();
            var categoryNames = catalog.Select(item => item.Category).Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.CurrentCultureIgnoreCase).OrderBy(name => name).ToList();

            synchronizing = true;
            groups.ItemsSource = categoryNames;
            groups.SelectedItem = categoryNames.FirstOrDefault(name => string.Equals(name, group, StringComparison.CurrentCultureIgnoreCase));
            group = groups.SelectedItem as string;
            if (group == null && filters.SelectedItem == null) filters.SelectedIndex = 0;
            synchronizing = false;
            Get<TextBlock>("GroupLabel").Visibility = categoryNames.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

            string filter = filters.SelectedItem as string;
            string query = search.Text.Trim();
            var visible = catalog.Where(item =>
                (group == null || string.Equals(item.Category, group, StringComparison.CurrentCultureIgnoreCase)) &&
                MatchesFilter(item, filter) &&
                (query.Length == 0 || Launcher.Matches(item.Name, query) ||
                    Launcher.Matches(item.Target, query) || Launcher.Matches(item.Category, query)));
            var order = filter == "Son açılanlar" || profile.Sort == "Son açılanlar"
                ? visible.OrderByDescending(item => Launcher.LastOpened(profile, item)) :
                profile.Sort == "Türe göre" ? visible.OrderBy(item => item.Kind) : visible.OrderBy(item => item.Name);
            var rows = order.ThenBy(item => item.Name).Select(item => new Row(item, profile.Compact)).ToList();

            entries.ItemsSource = rows;
            entries.SelectedItem = rows.FirstOrDefault(row => row.Entry.Id == id) ?? rows.FirstOrDefault();
            if (entries.SelectedItem != null) entries.ScrollIntoView(entries.SelectedItem);
            Get<TextBlock>("Count").Text = rows.Count.ToString();
            Get<TextBlock>("Section").Text = group ?? filter;
            var empty = Get<TextBlock>("Empty");
            empty.Text = query.Length > 0 ? "Eşleşen kayıt yok. Başka bir arama dene." :
                filter == "Son açılanlar" ? "Henüz açılan kayıt yok. Açtığın kayıtlar burada görünür." :
                "Bu görünümde kayıt yok.";
            empty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateDetails();
        }

        bool MatchesFilter(Entry item, string filter)
        {
            switch (filter)
            {
                case "Favoriler": return item.Favorite;
                case "Son açılanlar": return Launcher.LastOpened(profile, item) > 0;
                case "Projeler": return item.Kind == "Proje";
                case "Programlar": return item.Kind == "Program";
                case "Diğer hedefler": return item.Kind != "Program" && item.Kind != "Proje";
                default: return true;
            }
        }

        void UpdateDetails()
        {
            Entry selection = Selected;
            Get<TextBlock>("TitleText").Text = selection == null ? "Bir kayıt seç" : selection.Name;
            Get<TextBlock>("KindText").Text = selection == null ? "" :
                selection.Kind + (string.IsNullOrWhiteSpace(selection.Category) ? "" : "  ·  " + selection.Category);
            Get<StackPanel>("Details").Visibility = selection == null ? Visibility.Collapsed : Visibility.Visible;
            targets.Children.Clear();
            if (selection == null) return;

            pin.Content = selection.Favorite ? "_Favoriden çıkar" : "_Favoriye ekle";
            launch.IsEnabled = Launcher.Actions(selection, profile, true).Count > 0;
            foreach (var action in Launcher.Actions(selection, profile, false))
            {
                LaunchAction target = action;
                var grid = new DockPanel { Margin = new Thickness(0, 5, 0, 5), LastChildFill = true };
                var button = new Button { Content = "Aç", Margin = new Thickness(8, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center };
                AutomationProperties.SetName(button, action.Label + " aç");
                DockPanel.SetDock(button, Dock.Right);
                button.Click += (sender, args) => Run(selection, new[] { target });
                grid.Children.Add(button);
                var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                labels.Children.Add(new TextBlock { Text = action.Label, FontWeight = FontWeights.SemiBold });
                var path = new TextBlock { Text = action.Path, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis,
                    ToolTip = action.Path, Margin = new Thickness(0, 2, 0, 0) };
                path.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
                labels.Children.Add(path);
                grid.Children.Add(labels);
                targets.Children.Add(grid);
            }
        }

        void SetStatus(string text) { Get<TextBlock>("Status").Text = text; }

        void LaunchSelected()
        {
            Entry selected = Selected;
            if (selected != null) Run(selected, Launcher.Actions(selected, profile, true));
        }

        void Run(Entry selected, IEnumerable<LaunchAction> actions)
        {
            var opened = new List<string>();
            var failed = new List<string>();
            foreach (var action in actions)
            {
                try { action.Start(); opened.Add(action.Label); }
                catch (Exception error) { failed.Add(action.Label + " · " + error.Message); }
            }
            if (opened.Count == 0 && failed.Count == 0)
            {
                SetStatus("Düzenle bölümünden en az bir hedef etkinleştir.");
                return;
            }
            string message = opened.Count > 0 ? "Açıldı · " + string.Join(", ", opened) : "";
            if (failed.Count > 0) message += (message.Length > 0 ? "  |  " : "") + "Açılamadı · " + string.Join("  |  ", failed);
            SetStatus(message);
            if (opened.Count == 0) return;
            var next = Launcher.Clone(profile);
            next.History[selected.Id] = DateTime.UtcNow.Ticks;
            if (Commit(next, selected.Id)) SetStatus(message);
        }

        static void Put(Profile next, Entry entry)
        {
            next.Entries.RemoveAll(item => item.Id == entry.Id);
            next.Entries.Add(entry);
        }

        bool Commit(Profile next, string id = null)
        {
            try { Launcher.Save(file, next); }
            catch (Exception error)
            {
                MessageBox.Show(window, "Değişiklik kaydedilemedi.\n" + error.Message, "Proje Rampası",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
            profile = next;
            UpdateRows(id);
            return true;
        }

        void Edit(Entry entry)
        {
            var dialog = Dialogs.EntryDialog(window, entry);
            if (dialog == null) return;
            var next = Launcher.Clone(profile);
            Put(next, dialog);
            search.Clear();
            filters.SelectedIndex = 0;
            if (Commit(next, dialog.Id)) SetStatus("Kaydedildi · " + dialog.Name);
        }

        void ToggleFavorite()
        {
            if (Selected == null) return;
            var next = Launcher.Clone(profile);
            var item = Launcher.Clone(Selected);
            item.Favorite = !item.Favorite;
            Put(next, item);
            if (Commit(next, item.Id)) SetStatus(item.Name + (item.Favorite ? " favoriye eklendi" : " favoriden çıkarıldı"));
        }

        void Remove()
        {
            Entry item = Selected;
            if (item == null || MessageBox.Show(window, "“" + item.Name + "” listeden kaldırılsın mı?",
                "Kayıt kaldır", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            var next = Launcher.Clone(profile);
            next.Entries.RemoveAll(saved => saved.Id == item.Id);
            if (item.Id.StartsWith("project:", StringComparison.OrdinalIgnoreCase)) next.Hidden.Add(item.Id);
            if (Commit(next)) SetStatus("Listeden kaldırıldı · " + item.Name);
        }

        async Task Settings()
        {
            var next = Dialogs.SettingsDialog(window, profile);
            if (next == null || !Commit(next)) return;
            ApplyTheme();
            await Scan();
        }
    }
}
