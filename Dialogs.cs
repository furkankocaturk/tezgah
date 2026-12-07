using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace Tezgah
{
    public class Dialogs
    {
        readonly Window dialog;
        readonly StackPanel body;
        readonly TextBlock error;
        readonly Button save;

        Dialogs(Window owner, string title, double width)
        {
            dialog = new Window {
                Owner = owner, Title = title, Width = width, Height = 650, MinHeight = 400,
                MaxHeight = Math.Max(480, SystemParameters.WorkArea.Height - 42),
                WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
                ResizeMode = ResizeMode.CanResize, FontFamily = owner.FontFamily, FontSize = 14
            };
            dialog.SetResourceReference(Window.BackgroundProperty, "Surface");
            dialog.SetResourceReference(Window.ForegroundProperty, "Ink");
            dialog.Resources.MergedDictionaries.Add(owner.Resources);
            var layout = new DockPanel();
            var footer = new StackPanel { Margin = new Thickness(22, 8, 22, 16) };
            DockPanel.SetDock(footer, Dock.Bottom);
            error = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8),
                Visibility = Visibility.Collapsed };
            error.SetResourceReference(TextBlock.ForegroundProperty, "AccentText");
            footer.Children.Add(error);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            buttons.Children.Add(new Button { Content = "Vazgeç", IsCancel = true, Margin = new Thickness(0, 0, 8, 0) });
            save = new Button { Content = "Kaydet", IsDefault = true, Style = (Style)owner.Resources["Primary"] };
            buttons.Children.Add(save);
            footer.Children.Add(buttons);
            layout.Children.Add(footer);
            body = new StackPanel { Margin = new Thickness(22, 15, 22, 4) };
            body.Children.Add(new TextBlock { Text = title, FontSize = 22, FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 9) });
            layout.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            dialog.Content = layout;
        }

        void Error(string message)
        {
            error.Text = message;
            error.Visibility = Visibility.Visible;
        }

        static StackPanel Labelled(Panel parent, string caption)
        {
            var row = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            row.Children.Add(new TextBlock { Text = caption, Margin = new Thickness(0, 0, 0, 4),
                FontWeight = FontWeights.SemiBold, FontSize = 13 });
            parent.Children.Add(row);
            return row;
        }

        static TextBox Field(Panel parent, string caption, string value, params Tuple<string, Func<string>>[] pickers)
        {
            var row = Labelled(parent, caption);
            var dock = new DockPanel();
            var input = new TextBox { Text = value ?? "", MinHeight = 34, VerticalContentAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(input, caption);
            foreach (var picker in pickers.Reverse())
            {
                var button = new Button { Content = picker.Item1, Margin = new Thickness(6, 0, 0, 0) };
                DockPanel.SetDock(button, Dock.Right);
                button.Click += (sender, args) =>
                {
                    string chosen = picker.Item2();
                    if (!string.IsNullOrEmpty(chosen)) input.Text = chosen;
                };
                dock.Children.Add(button);
            }
            dock.Children.Add(input);
            row.Children.Add(dock);
            return input;
        }

        static ComboBox Choice(Panel parent, string label, string current, params string[] choices)
        {
            var input = new ComboBox { ItemsSource = choices, SelectedItem = current, Height = 32,
                VerticalContentAlignment = VerticalAlignment.Center };
            if (input.SelectedIndex < 0) input.SelectedIndex = 0;
            AutomationProperties.SetName(input, label);
            Labelled(parent, label).Children.Add(input);
            return input;
        }

        static CheckBox Check(Panel parent, string caption, bool value)
        {
            var check = new CheckBox { Content = caption, IsChecked = value, Margin = new Thickness(0, 4, 0, 6),
                VerticalContentAlignment = VerticalAlignment.Center };
            check.SetResourceReference(Control.ForegroundProperty, "Ink");
            parent.Children.Add(check);
            return check;
        }

        string Folder()
        {
            using (var picker = new Forms.FolderBrowserDialog { ShowNewFolderButton = false })
                return picker.ShowDialog(new NativeOwner(dialog)) == Forms.DialogResult.OK ? picker.SelectedPath : null;
        }

        string File(string filter)
        {
            var picker = new OpenFileDialog { Filter = filter, CheckFileExists = true };
            return picker.ShowDialog(dialog) == true ? picker.FileName : null;
        }

        class NativeOwner : Forms.IWin32Window
        {
            readonly Window window;
            public NativeOwner(Window window) { this.window = window; }
            public IntPtr Handle { get { return new System.Windows.Interop.WindowInteropHelper(window).Handle; } }
        }

        static string PathValue(string value)
        {
            return Path.GetFullPath(Environment.ExpandEnvironmentVariables(value.Trim().Trim('"')));
        }

        const string ProgramFilter = "Programlar ve kısayollar|*.exe;*.lnk;*.cmd;*.bat;*.com;*.appref-ms|Tüm dosyalar|*.*";

        public static Entry EntryDialog(Window owner, Entry current)
        {
            var d = new Dialogs(owner, current == null ? "Kayıt ekle" : "Kaydı düzenle", 550);
            var entry = current == null ? new Entry {
                Id = Guid.NewGuid().ToString("N"), Kind = "Program",
                OpenFolder = true, OpenEditor = true, OpenUrl = true
            } : Launcher.Clone(current);
            var kind = Choice(d.body, "Kayıt türü", entry.Kind, "Program", "Proje", "Klasör", "Dosya", "Bağlantı");
            kind.IsEnabled = current == null;
            var name = Field(d.body, "Ad", entry.Name);
            var group = Field(d.body, "Grup (isteğe bağlı)", entry.Category);
            var folders = new StackPanel();
            var files = new StackPanel();
            var links = new StackPanel();
            var project = new StackPanel();
            var program = new StackPanel();
            foreach (var container in new[] { folders, files, links, project, program }) d.body.Children.Add(container);
            var folder = Field(folders, "Klasör yolu", current == null ? "" : entry.Target, Tuple.Create("Klasör seç", (Func<string>)d.Folder));
            var file = Field(files, "Dosya yolu", current == null ? "" : entry.Target,
                Tuple.Create("Dosya seç", (Func<string>)(() => d.File((string)kind.SelectedItem == "Program" ? ProgramFilter : "Tüm dosyalar|*.*"))));
            var link = Field(links, "Web adresi", current == null ? "" : entry.Target);
            var editor = Field(project, "Proje editörü (boşsa varsayılan)", entry.Editor,
                Tuple.Create("Program seç", (Func<string>)(() => d.File(ProgramFilter))));
            var url = Field(project, "Test adresi (isteğe bağlı)", entry.Url);
            var editorArgs = Field(project, "Editör argümanları · {klasör} kullanılabilir", entry.Arguments);
            var openFolder = Check(project, "Başlat ile klasörü aç", entry.OpenFolder);
            var openEditor = Check(project, "Başlat ile editörü aç", entry.OpenEditor);
            var openUrl = Check(project, "Başlat ile test adresini aç", entry.OpenUrl);
            var arguments = Field(program, "Program argümanları (isteğe bağlı)", entry.Arguments);
            var working = Field(program, "Çalışma klasörü (isteğe bağlı)", entry.WorkingDirectory,
                Tuple.Create("Klasör seç", (Func<string>)d.Folder));
            var favorite = Check(d.body, "Favorilere ekle", entry.Favorite);

            Action showFields = () =>
            {
                string type = (string)kind.SelectedItem;
                folders.Visibility = type == "Proje" || type == "Klasör" ? Visibility.Visible : Visibility.Collapsed;
                files.Visibility = type == "Program" || type == "Dosya" ? Visibility.Visible : Visibility.Collapsed;
                links.Visibility = type == "Bağlantı" ? Visibility.Visible : Visibility.Collapsed;
                project.Visibility = type == "Proje" ? Visibility.Visible : Visibility.Collapsed;
                program.Visibility = type == "Program" ? Visibility.Visible : Visibility.Collapsed;
            };
            kind.SelectionChanged += (sender, args) => showFields();
            showFields();
            d.dialog.Loaded += (sender, args) => name.Focus();
            d.save.Click += (sender, args) =>
            {
                try
                {
                    entry.Kind = (string)kind.SelectedItem;
                    bool isFolder = entry.Kind == "Proje" || entry.Kind == "Klasör";
                    bool isLink = entry.Kind == "Bağlantı";
                    string raw = (isFolder ? folder.Text : isLink ? link.Text : file.Text).Trim();
                    if (raw.Length == 0) throw new IOException("Bir hedef gir veya seç.");
                    entry.Target = isLink ? raw : PathValue(raw);
                    if (isLink && !Launcher.IsUrl(entry.Target)) throw new IOException("http:// veya https:// ile başlayan bir web adresi gir.");
                    if (!isLink && !(isFolder ? Directory.Exists(entry.Target) : System.IO.File.Exists(entry.Target)))
                        throw new IOException(isFolder ? "Klasör bulunamadı." : "Dosya bulunamadı.");

                    entry.Name = name.Text.Trim();
                    if (entry.Name.Length == 0)
                        entry.Name = isLink ? new Uri(entry.Target).Host : Path.GetFileName(entry.Target.TrimEnd('\\'));
                    if (entry.Name.Length == 0) entry.Name = entry.Target;
                    entry.Category = group.Text.Trim();
                    entry.Favorite = favorite.IsChecked == true;
                    entry.Arguments = entry.Kind == "Program" ? arguments.Text.Trim() : entry.Kind == "Proje" ? editorArgs.Text.Trim() : "";
                    if (entry.Kind == "Program")
                    {
                        entry.WorkingDirectory = string.IsNullOrWhiteSpace(working.Text) ? "" : PathValue(working.Text);
                        if (entry.WorkingDirectory.Length > 0 && !Directory.Exists(entry.WorkingDirectory))
                            throw new IOException("Çalışma klasörü bulunamadı.");
                    }
                    if (entry.Kind == "Proje")
                    {
                        entry.Editor = string.IsNullOrWhiteSpace(editor.Text) ? "" : PathValue(editor.Text);
                        if (entry.Editor.Length > 0 && !System.IO.File.Exists(entry.Editor))
                            throw new IOException("Editör dosyası bulunamadı.");
                        entry.Url = url.Text.Trim();
                        if (entry.Url.Length > 0 && !Launcher.IsUrl(entry.Url))
                            throw new IOException("Test adresine http:// veya https:// ile başlayan bir adres gir.");
                        entry.OpenFolder = openFolder.IsChecked == true;
                        entry.OpenEditor = openEditor.IsChecked == true;
                        entry.OpenUrl = openUrl.IsChecked == true;
                    }
                    d.dialog.DialogResult = true;
                }
                catch (Exception error) { d.Error(error.Message); }
            };
            return d.dialog.ShowDialog() == true ? entry : null;
        }

        public static Profile SettingsDialog(Window owner, Profile current)
        {
            var d = new Dialogs(owner, "Ayarlar", 550);
            var next = Launcher.Clone(current);
            var theme = Choice(d.body, "Tema", current.Theme, "Koyu", "Açık", "Sistem");
            var accent = Choice(d.body, "Vurgu rengi", current.Accent, "Kehribar", "Adaçayı", "Mavi");
            var sort = Choice(d.body, "Sıralama", current.Sort, "Ada göre", "Son açılanlar", "Türe göre");
            var compact = Check(d.body, "Sıkı liste görünümü", current.Compact);
            var discover = Check(d.body, "Projeleri otomatik bul", current.Discover);
            var roots = Field(d.body, "Taranacak klasörler (her satıra bir yol)", string.Join(Environment.NewLine, current.Roots));
            roots.AcceptsReturn = true;
            roots.VerticalContentAlignment = VerticalAlignment.Top;
            roots.Height = 71;
            roots.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            var addRoot = new Button { Content = "Tarama klasörü ekle", HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 0, 0, 10) };
            addRoot.Click += (sender, args) =>
            {
                string folder = d.Folder();
                if (folder != null) roots.Text = string.IsNullOrWhiteSpace(roots.Text) ? folder : roots.Text.TrimEnd() + Environment.NewLine + folder;
            };
            d.body.Children.Add(addRoot);
            var editor = Field(d.body, "Varsayılan editör", current.Editor, Tuple.Create("Program seç", (Func<string>)(() => d.File(ProgramFilter))));
            var restore = Check(d.body, "Gizlenen projeleri listeye geri al", false);
            restore.IsEnabled = current.Hidden.Count > 0;

            d.save.Click += (sender, args) =>
            {
                try
                {
                    next.Editor = string.IsNullOrWhiteSpace(editor.Text) ? "" : PathValue(editor.Text);
                    if (next.Editor.Length > 0 && !System.IO.File.Exists(next.Editor)) throw new IOException("Editör dosyası bulunamadı.");
                    next.Roots = roots.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                        .Where(value => !string.IsNullOrWhiteSpace(value)).Select(PathValue)
                        .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                    if (discover.IsChecked == true && next.Roots.Length == 0)
                        throw new IOException("Otomatik keşif için en az bir klasör ekle.");
                    next.Theme = (string)theme.SelectedItem;
                    next.Accent = (string)accent.SelectedItem;
                    next.Sort = (string)sort.SelectedItem;
                    next.Compact = compact.IsChecked == true;
                    next.Discover = discover.IsChecked == true;
                    if (restore.IsChecked == true) next.Hidden.Clear();
                    d.dialog.DialogResult = true;
                }
                catch (Exception error) { d.Error(error.Message); }
            };
            return d.dialog.ShowDialog() == true ? next : null;
        }
    }
}