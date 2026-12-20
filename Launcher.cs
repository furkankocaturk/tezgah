using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Tezgah
{
    public class Entry
    {
        public string Id { get; set; }
        public string Kind { get; set; }
        public string Name { get; set; }
        public string Target { get; set; }
        public string Category { get; set; }
        public string Editor { get; set; }
        public string Url { get; set; }
        public string Arguments { get; set; }
        public string WorkingDirectory { get; set; }
        public bool Favorite { get; set; }
        public bool OpenFolder { get; set; }
        public bool OpenEditor { get; set; }
        public bool OpenUrl { get; set; }

    }

    public class Profile
    {
        public string Theme { get; set; }
        public string Accent { get; set; }
        public string Sort { get; set; }
        public bool Compact { get; set; }
        public bool Discover { get; set; }
        public string Editor { get; set; }
        public string[] Roots { get; set; }
        public List<Entry> Entries { get; set; }
        public List<string> Hidden { get; set; }
        public Dictionary<string, long> History { get; set; }

        public Profile()
        {
            Theme = "Koyu";
            Accent = "Kehribar";
            Sort = "Ada göre";
            Discover = true;
            Roots = Launcher.DefaultRoots(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            Entries = new List<Entry>();
            Hidden = new List<string>();
            History = new Dictionary<string, long>();
            Editor = Launcher.FindEditor();
        }
    }

    public class LaunchAction
    {
        public string Label;
        public string Path;
        public string Args;
        public string Directory;

        public LaunchAction(string label, string path, string args = "", string directory = "")
        {
            Label = label;
            Path = path;
            Args = args;
            Directory = directory;
        }

        public void Start()
        {
            var info = new ProcessStartInfo(Path, Args) { UseShellExecute = true };
            if (!string.IsNullOrWhiteSpace(Directory))
            {
                if (!System.IO.Directory.Exists(Directory))
                    throw new IOException("Çalışma klasörü bulunamadı.");
                info.WorkingDirectory = Directory;
            }
            if (!Launcher.IsUrl(Path) && !File.Exists(Path) && !System.IO.Directory.Exists(Path))
                throw new IOException("Hedef bulunamadı.");
            using (Process.Start(info)) { }
        }
    }

    public static class Launcher
    {
        static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer();
        static readonly string[] Markers = {
            ".git", "package.json", "go.mod", "Cargo.toml", "pyproject.toml", "requirements.txt",
            "pubspec.yaml", "composer.json", "pom.xml", "build.gradle", "build.gradle.kts",
            "CMakeLists.txt", "settings.gradle", "settings.gradle.kts", "project.godot"
        };
        static readonly string[] Extensions = { ".sln", ".slnx", ".csproj", ".vcxproj", ".uproject", ".xcodeproj" };
        static readonly StringComparer PathComparer = StringComparer.OrdinalIgnoreCase;

        public static string[] DefaultRoots(string desktop)
        {
            string projects = Path.Combine(desktop, "Projeler");
            return Directory.Exists(projects) ? new[] { desktop, projects } : new[] { desktop };
        }

        public static long LastOpened(Profile profile, Entry entry)
        {
            long ticks;
            return profile.History != null && profile.History.TryGetValue(entry.Id, out ticks) ? ticks : 0;
        }

        public static string FindEditor()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string apps = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            return new[] {
                Path.Combine(local, @"Programs\Microsoft VS Code\Code.exe"),
                Path.Combine(apps, @"Microsoft VS Code\Code.exe"),
                Path.Combine(local, @"Programs\cursor\Cursor.exe"),
                Path.Combine(apps, @"VSCodium\VSCodium.exe")
            }.FirstOrDefault(File.Exists) ?? "";
        }

        public static Profile Load(string file)
        {
            if (!File.Exists(file)) return new Profile();
            var profile = Serializer.Deserialize<Profile>(File.ReadAllText(file));
            if (profile == null || profile.Entries == null || profile.Hidden == null || profile.Roots == null)
                throw new InvalidDataException("Ayar dosyası okunamadı.");
            if (profile.History == null) profile.History = new Dictionary<string, long>();
            return profile;
        }

        public static void Save(string file, Profile profile)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, Serializer.Serialize(profile), new UTF8Encoding(false));
                if (File.Exists(file))
                    File.Replace(temporary, file, file + ".bak");
                else
                    File.Move(temporary, file);
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }

        public static T Clone<T>(T value)
        {
            return Serializer.Deserialize<T>(Serializer.Serialize(value));
        }

        public static bool IsUrl(string candidate)
        {
            Uri uri;
            return Uri.TryCreate(candidate, UriKind.Absolute, out uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) &&
                uri.Host.Length > 0;
        }

        public static bool Matches(string data, string query)
        {
            string left = (data ?? "").Replace('ı', 'i').Replace('İ', 'I');
            string right = query.Replace('ı', 'i').Replace('İ', 'I');
            return CultureInfo.GetCultureInfo("tr-TR").CompareInfo.IndexOf(left, right,
                CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0 ||
                CultureInfo.InvariantCulture.CompareInfo.IndexOf(left, right,
                    CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
        }

        public static List<Entry> Discover(IEnumerable<string> roots, List<string> warnings)
        {
            var found = new List<Entry>();
            var visited = new HashSet<string>(PathComparer);
            foreach (string root in roots)
            {
                try
                {
                    if (!Directory.Exists(root))
                    {
                        warnings.Add(root + " bulunamadı.");
                        continue;
                    }
                    foreach (string dir in Directory.GetDirectories(root))
                    {
                        if (!visited.Add(dir)) continue;
                        try
                        {
                            FileAttributes attrs = File.GetAttributes(dir);
                            if ((attrs & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) != 0)
                                continue;
                            if (!Markers.Any(marker => File.Exists(Path.Combine(dir, marker)) ||
                                    Directory.Exists(Path.Combine(dir, marker))) &&
                                !Directory.EnumerateFileSystemEntries(dir).Any(path =>
                                    Extensions.Contains(Path.GetExtension(path), PathComparer)))
                                continue;
                            found.Add(new Entry {
                                Id = "project:" + dir, Kind = "Proje", Name = Path.GetFileName(dir),
                                Target = dir, OpenFolder = true, OpenEditor = true, OpenUrl = true,
                                Url = ReadLocalAddress(dir)
                            });
                        }
                        catch (UnauthorizedAccessException) { warnings.Add(dir + " okunamadı."); }
                        catch (IOException) { warnings.Add(dir + " okunamadı."); }
                    }
                }
                catch (UnauthorizedAccessException) { warnings.Add(root + " okunamadı."); }
                catch (IOException) { warnings.Add(root + " okunamadı."); }
            }
            return found;
        }

        static string ReadLocalAddress(string dir)
        {
            try
            {
                string settings = Path.Combine(dir, @"Properties\launchSettings.json");
                if (!File.Exists(settings) || new FileInfo(settings).Length > 262144) return "";
                var options = Regex.Matches(File.ReadAllText(settings),
                    "\"applicationUrl\"[\\s]*:[\\s]*\"([^\"]+)\"");
                foreach (Match option in options)
                    foreach (string address in option.Groups[1].Value.Split(';'))
                    {
                        Uri uri;
                        if (IsUrl(address.Trim()) && Uri.TryCreate(address.Trim(), UriKind.Absolute, out uri)
                            && uri.IsLoopback) return address.Trim();
                    }
            }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
            return "";
        }

        public static List<LaunchAction> Actions(Entry entry, Profile profile, bool enabledOnly)
        {
            var actions = new List<LaunchAction>();
            if (entry.Kind != "Proje")
            {
                actions.Add(new LaunchAction(entry.Kind == "Bağlantı" ? "Tarayıcı" : entry.Kind,
                    entry.Target, entry.Kind == "Program" ? entry.Arguments : "",
                    entry.Kind == "Program" && !string.IsNullOrWhiteSpace(entry.WorkingDirectory)
                        ? entry.WorkingDirectory
                        : entry.Kind == "Program" ? Path.GetDirectoryName(entry.Target) : ""));
                return actions;
            }

            if (!enabledOnly || entry.OpenFolder)
                actions.Add(new LaunchAction("Klasör", entry.Target));
            string editor = string.IsNullOrWhiteSpace(entry.Editor) ? profile.Editor : entry.Editor;
            if ((!enabledOnly || entry.OpenEditor) && !string.IsNullOrWhiteSpace(editor))
            {
                string folder = "\"" + entry.Target + (entry.Target.EndsWith("\\") ? "\\" : "") + "\"";
                string arguments = string.IsNullOrWhiteSpace(entry.Arguments)
                    ? folder : entry.Arguments.Replace("{klasör}", folder);
                actions.Add(new LaunchAction("Editör", editor, arguments, entry.Target));
            }
            if ((!enabledOnly || entry.OpenUrl) && IsUrl(entry.Url))
                actions.Add(new LaunchAction("Tarayıcı", entry.Url));
            return actions;
        }
    }
}
