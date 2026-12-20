using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Tezgah
{
    public static class SelfCheck
    {
        static void Check(bool result, string label, List<string> log)
        {
            if (!result) throw new InvalidOperationException(label);
            log.Add("OK · " + label);
        }

        public static int Run(string report)
        {
            var log = new List<string>();
            string root = Path.Combine(Path.GetTempPath(), "Tezgah-Test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                string folder = Directory.CreateDirectory(Path.Combine(root, "İş Projesi")).FullName;
                string editor = Path.Combine(Environment.SystemDirectory, "notepad.exe");
                File.WriteAllText(Path.Combine(folder, "uygulama.csproj"), "<Project/>");
                Directory.CreateDirectory(Path.Combine(folder, "Properties"));
                File.WriteAllText(Path.Combine(folder, @"Properties\launchSettings.json"),
                    "{\"profiles\":{\"app\":{\"applicationUrl\":\"http://example.org:3001;http://localhost:4137\"}}}");
                Directory.CreateDirectory(Path.Combine(root, "Boş klasör"));
                var warnings = new List<string>();
                var found = Launcher.Discover(new[] { root, root, Path.Combine(root, "eksik") }, warnings);
                Check(found.Count == 1 && warnings.Count == 1, "Proje keşfi, kopya kök ve eksik klasör", log);
                Check(Launcher.DefaultRoots(root).SequenceEqual(new[] { root }), "Projeler klasörü yokken varsayılan tarama", log);
                string projects = Directory.CreateDirectory(Path.Combine(root, "Projeler")).FullName;
                string nestedProject = Directory.CreateDirectory(Path.Combine(projects, "Ornek")).FullName;
                File.WriteAllText(Path.Combine(nestedProject, "package.json"), "{}");
                Check(Launcher.Discover(Launcher.DefaultRoots(root), new List<string>()).Any(item => item.Target == nestedProject),
                    "Masaüstü Projeler klasöründe proje keşfi", log);
                Entry entry = found.Single();
                Check(entry.Url == "http://localhost:4137", "Yalnız yerel test adresi keşfi", log);
                var profile = new Profile { Editor = editor, Roots = new[] { root }, Theme = "Açık", Compact = true };
                var actions = Launcher.Actions(entry, profile, true);
                Check(actions.Select(action => action.Label).SequenceEqual(new[] { "Klasör", "Editör", "Tarayıcı" }) &&
                    actions[1].Args == "\"" + folder + "\"", "Tek tık planı ve boşluklu klasör yolu", log);
                entry.OpenEditor = false;
                Check(Launcher.Actions(entry, profile, true).Count == 2 &&
                    Launcher.Actions(entry, profile, false).Count == 3, "Proje eylemlerini ayrı seçme", log);
                Check(Launcher.Matches("İş Projesi", "is projesi") && !Launcher.IsUrl("file:///C:/Windows"),
                    "Türkçe arama ve adres doğrulama", log);
                var app = new Entry { Id = "test-program", Kind = "Program", Name = "Test", Target = editor,
                    Category = "Araçlar", WorkingDirectory = folder, Arguments = "/test" };
                var appAction = Launcher.Actions(app, profile, true).Single();
                Check(appAction.Args == "/test" && appAction.Directory == folder, "Program argümanları ve çalışma klasörü", log);
                profile.Entries.Add(app);
                profile.Entries.Add(entry);
                Check(Launcher.LastOpened(profile, app) == 0, "Açılmamış kayıt geçmişi", log);
                profile.History[app.Id] = DateTime.UtcNow.Ticks;
                string file = Path.Combine(root, "profil.json");
                Launcher.Save(file, profile);
                profile.Entries[0].Favorite = true;
                Launcher.Save(file, profile);
                var saved = Launcher.Load(file);
                Check(Launcher.LastOpened(saved, app) == profile.History[app.Id] && Launcher.LastOpened(saved, entry) == 0,
                    "Açılış geçmişi yeniden yüklemede korunuyor", log);
                Check(saved.Entries[0].Favorite && saved.Entries[0].Category == "Araçlar" && saved.Theme == "Açık" &&
                    saved.Compact && !Launcher.Load(file + ".bak").Entries[0].Favorite,
                    "Yeniden yükleme, ayarlar ve önceki profil yedeği", log);
                try
                {
                    new LaunchAction("Eksik", Path.Combine(root, "yok.exe")).Start();
                    throw new InvalidOperationException("Eksik hedef hatası bekleniyordu.");
                }
                catch (IOException) { log.Add("OK · Eksik hedef güvenli hata veriyor"); }
                return 0;
            }
            catch (Exception error)
            {
                log.Add(error.ToString());
                return 1;
            }
            finally
            {
                File.WriteAllLines(report, log);
            }
        }
    }
}
