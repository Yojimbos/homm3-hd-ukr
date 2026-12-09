using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("HOMM3 HD — українська локалізація")]
[assembly: AssemblyCompany("Ants")]
[assembly: AssemblyVersion("0.1.0.0")]

static class Setup
{
    const string Title = "Українізатор Heroes III HD Edition";
    const string RegistryPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\HOMM3-HD-UK";
    static readonly string Store = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "HOMM3 HD Ukr");
    static readonly Assembly Package = typeof(Setup).Assembly;

    [STAThread]
    static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool uninstall = args.Length == 1 && args[0] == "/uninstall";
        using (var mutex = new Mutex(false, @"Global\HOMM3-HD-UK-Setup"))
        {
            if (!mutex.WaitOne(0))
            {
                MessageBox.Show("Інсталятор уже відкрито.", Title);
                return;
            }
            try
            {
                var patch = new Patch(Store, Package);
                if (uninstall)
                {
                    if (MessageBox.Show("Відновити оригінальні файли гри?", Title,
                            MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                    EnsureClosed();
                    patch.Remove();
                    Registry.LocalMachine.DeleteSubKey(RegistryPath, false);
                    string uninstaller = Path.Combine(Store, "HOMM3-HD-UK-Uninstall.exe");
                    // Windows releases the running image after exit. A bounded delayed cleanup
                    // targets this fixed installer-owned path only.
                    var process = new ProcessStartInfo("powershell.exe",
                        "-NoProfile -NonInteractive -Command \"Wait-Process -Id " + Process.GetCurrentProcess().Id +
                        " -Timeout 30 -ErrorAction SilentlyContinue; [IO.File]::Delete('" +
                        uninstaller.Replace("'", "''") + "')\"");
                    process.CreateNoWindow = true;
                    process.UseShellExecute = false;
                    Process.Start(process);
                    MessageBox.Show("Оригінальні файли відновлено.", Title);
                }
                else
                    Application.Run(CreateForm(patch));
            }
            catch (Exception error)
            {
                MessageBox.Show(error.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { mutex.ReleaseMutex(); }
        }
    }

    static void EnsureClosed()
    {
        foreach (string name in new[] { "HOMM3 2.0", "HOMM3Launcher", "mapEditor" })
        {
            var processes = Process.GetProcessesByName(name);
            foreach (var process in processes) process.Dispose();
            if (processes.Length != 0)
                throw new IOException("Закрийте гру, її програму запуску та редактор карт.");
        }
    }

    static Form CreateForm(Patch patch)
    {
        var form = new Form { Text = Title, ClientSize = new Size(590, 350),
            StartPosition = FormStartPosition.CenterScreen, FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, Font = new Font("Segoe UI", 10) };
        var explanation = new Label { Left = 20, Top = 18, Width = 550, Height = 116, UseMnemonic = false,
            Text = "Heroes of Might & Magic III — HD Edition\r\nУкраїнізатор замінює ресурси англійської версії.\r\nАвтор українізатора: Ants.\r\nПереклад підготовлено за допомогою ШІ. Ants особисто тестував його в грі.\r\nПитання та відгуки: github.com/Yojimbos" };
        var steam = new RadioButton { Left = 20, Top = 140, Width = 550, Text = "Steam — знайти гру автоматично", Checked = true };
        var manual = new RadioButton { Left = 20, Top = 167, Width = 550, Text = "Указати теку гри вручну" };
        var directory = new TextBox { Left = 20, Top = 204, Width = 445, ReadOnly = true };
        var browse = new Button { Left = 472, Top = 241, Width = 96, Height = 29, Text = "Огляд…" };
        var status = new Label { Left = 20, Top = 241, Width = 550, Height = 56 };
        var install = new Button { Left = 307, Top = 301, Width = 126, Height = 31, Text = "Встановити" };
        var cancel = new Button { Left = 442, Top = 301, Width = 126, Height = 31, Text = "Закрити" };
        Action select = delegate {
            directory.ReadOnly = steam.Checked;
            browse.Enabled = manual.Checked;
            if (steam.Checked) directory.Text = SteamGame() ?? "";
            status.Text = steam.Checked && directory.Text.Length == 0
                ? "Steam-копію не знайдено. Виберіть теку вручну."
                : "Перед змінами інсталятор перевірить версію гри та створить резервну копію.";
        };
        steam.CheckedChanged += delegate { select(); };
        manual.CheckedChanged += delegate { select(); };
        browse.Click += delegate {
            using (var dialog = new FolderBrowserDialog { Description = "Виберіть теку з HOMM3 2.0.exe" })
                if (dialog.ShowDialog(form) == DialogResult.OK) directory.Text = dialog.SelectedPath;
        };
        cancel.Click += delegate { form.Close(); };
        install.Click += delegate {
            form.Enabled = false;
            form.UseWaitCursor = true;
            try
            {
                EnsureClosed();
                patch.Install(directory.Text, delegate {
                    string helper = Path.Combine(Store, "HOMM3-HD-UK-Uninstall.exe");
                    if (!String.Equals(Application.ExecutablePath, helper, StringComparison.OrdinalIgnoreCase))
                        File.Copy(Application.ExecutablePath, helper, true);
                    using (var key = Registry.LocalMachine.CreateSubKey(RegistryPath))
                    {
                        key.SetValue("DisplayName", Title);
                        key.SetValue("Publisher", "Ants");
                        key.SetValue("DisplayVersion", "0.1.0");
                        key.SetValue("InstallLocation", directory.Text);
                        key.SetValue("UninstallString", "\"" + helper + "\" /uninstall");
                        key.SetValue("NoModify", 1);
                        key.SetValue("NoRepair", 1);
                    }
                });
                MessageBox.Show(form, "Готово. Виберіть English у Steam і запускайте гру звичайним способом.", Title);
                form.Close();
            }
            catch (Exception error)
            {
                MessageBox.Show(form, error.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (!form.IsDisposed) { form.Enabled = true; form.UseWaitCursor = false; }
            }
        };
        form.Controls.AddRange(new Control[] { explanation, steam, manual, directory, browse, status, install, cancel });
        form.AcceptButton = install;
        form.CancelButton = cancel;
        select();
        return form;
    }

    internal static IEnumerable<string> LibraryGames(string root)
    {
        var libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { root };
        string list = Path.Combine(root, "steamapps", "libraryfolders.vdf");
        if (File.Exists(list))
            foreach (Match entry in Regex.Matches(File.ReadAllText(list), "\"path\"\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase))
                libraries.Add(entry.Groups[1].Value.Replace(@"\\", @"\"));
        foreach (string library in libraries)
        {
            string apps = Path.Combine(library, "steamapps");
            string manifest = Path.Combine(apps, "appmanifest_297000.acf");
            if (!File.Exists(manifest)) continue;
            Match match = Regex.Match(File.ReadAllText(manifest), "\"installdir\"\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase);
            string name = match.Groups[1].Value;
            if (name.Length == 0 || name == "." || name == ".." || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                continue;
            string directory = Path.Combine(apps, "common", name);
            if (File.Exists(Path.Combine(directory, "HOMM3 2.0.exe"))) yield return directory;
        }
    }

    static string SteamGame()
    {
        var roots = new[] {
            Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string,
            Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam", "InstallPath", null) as string,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam") };
        foreach (string root in roots.Where(r => !String.IsNullOrEmpty(r)))
            try
            {
                string match = LibraryGames(root).FirstOrDefault();
                if (match != null) return match;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        return null;
    }
}

sealed class Patch
{
    sealed class Entry
    {
        public string Path, Original, Localized;
    }

    readonly string store, state, gameHash;
    readonly Entry[] files;
    readonly Assembly package;
    string Journal { get { return Path.Combine(state, "game.txt"); } }

    internal Patch(string store, Assembly package)
    {
        this.store = store;
        this.state = Path.Combine(store, "Originals");
        this.package = package;
        using (var reader = new StreamReader(package.GetManifestResourceStream("PatchManifest")))
        {
            gameHash = reader.ReadLine();
            var entries = new List<Entry>();
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                string[] parts = line.Split('\t');
                entries.Add(new Entry { Path = parts[0], Original = parts[1], Localized = parts[2] });
            }
            files = entries.ToArray();
        }
    }

    static string Hash(string path)
    {
        using (var hash = SHA256.Create())
        using (var data = File.OpenRead(path))
            return BitConverter.ToString(hash.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
    }

    static void VerifyPath(string path)
    {
        string current = path;
        while (current != null)
        {
            if ((File.Exists(current) || Directory.Exists(current)) &&
                (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Символічне посилання в шляху: " + current);
            current = Path.GetDirectoryName(current);
        }
    }

    string Original(Entry file) { return Path.Combine(state, file.Path); }

    void ValidateBackup()
    {
        foreach (var file in files)
        {
            VerifyPath(Original(file));
            if (!File.Exists(Original(file)) || Hash(Original(file)) != file.Original)
                throw new IOException("Резервна копія відсутня або пошкоджена: " + file.Path);
        }
    }

    bool[] Inspect(string game, bool allowLocalized)
    {
        var patched = new bool[files.Length];
        var conflicts = new List<string>();
        for (int i = 0; i < files.Length; i++)
        {
            var file = files[i];
            string path = Path.Combine(game, file.Path);
            VerifyPath(path);
            string hash = File.Exists(path) ? Hash(path) : "";
            if (allowLocalized && hash == file.Localized) patched[i] = true;
            else if (hash != file.Original) conflicts.Add(file.Path);
        }
        if (conflicts.Count != 0)
            throw new IOException("Виявлено відсутні або змінені файли. Гру не змінено.\r\n" +
                String.Join("\r\n", conflicts.Take(10)) + "\r\nРезервні копії зберігаються в: " + state);
        return patched;
    }

    internal void Install(string requested, Action register = null)
    {
        if (String.IsNullOrWhiteSpace(requested)) throw new IOException("Укажіть теку гри.");
        string game = Path.GetFullPath(requested.Trim()).TrimEnd(Path.DirectorySeparatorChar);
        VerifyPath(game);
        VerifyPath(store);
        string exe = Path.Combine(game, "HOMM3 2.0.exe");
        VerifyPath(exe);
        if (!File.Exists(exe) || Hash(exe) != gameHash)
            throw new IOException("Ця версія Heroes III HD Edition несумісна. Потрібна підтримувана чиста англомовна збірка.");
        bool existing = File.Exists(Journal);
        if (existing && !String.Equals(game, File.ReadAllText(Journal), StringComparison.OrdinalIgnoreCase))
            throw new IOException("Спочатку видаліть українізатор з попередньої теки.");
        bool[] patched = Inspect(game, existing);
        if (existing) ValidateBackup();
        else
        {
            Directory.CreateDirectory(state);
            foreach (var file in files)
            {
                string dest = Original(file);
                VerifyPath(dest);
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                File.Copy(Path.Combine(game, file.Path), dest, true);
            }
            ValidateBackup();
            string tempJournal = Journal + ".tmp";
            File.WriteAllText(tempJournal, game, Encoding.UTF8);
            File.Move(tempJournal, Journal);
        }

        if (register != null) register();
        var changed = new List<Entry>();
        try
        {
            using (var payload = new GZipStream(package.GetManifestResourceStream("PatchPayload"), CompressionMode.Decompress))
            using (var reader = new BinaryReader(payload))
            {
                for (int i = 0; i < files.Length; i++)
                {
                    var file = files[i];
                    byte[] patchedBytes = Decode(reader, File.ReadAllBytes(Original(file)));
                    if (!patched[i])
                    {
                        Replace(Path.Combine(game, file.Path), patchedBytes, file.Original, file.Localized);
                        changed.Add(file);
                    }
                }
                if (payload.ReadByte() != -1) throw new IOException("Зайві дані в пакеті.");
            }
        }
        catch (Exception installError)
        {
            try
            {
                foreach (var file in Enumerable.Reverse(changed))
                    Replace(Path.Combine(game, file.Path), File.ReadAllBytes(Original(file)), file.Localized, file.Original);
            }
            catch (Exception rollbackError)
            {
                throw new IOException(installError.Message + "\r\nВідкат перервано. Повторіть встановлення або видалення.\r\n" + rollbackError.Message);
            }
            throw;
        }
    }

    internal void Remove()
    {
        VerifyPath(store);
        if (!File.Exists(Journal)) return;
        string game = File.ReadAllText(Journal);
        ValidateBackup();
        bool[] patched = Inspect(game, true);
        for (int i = 0; i < files.Length; i++)
            if (patched[i])
                Replace(Path.Combine(game, files[i].Path), File.ReadAllBytes(Original(files[i])),
                    files[i].Localized, files[i].Original);
        // Delete only known files after all originals have been restored.
        File.Delete(Journal);
        foreach (var file in files) File.Delete(Original(file));
    }

    static void Replace(string dest, byte[] bytes, string before, string after)
    {
        string temp = Path.Combine(Path.GetDirectoryName(dest), ".homm3uk-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            if (Hash(temp) != after || Hash(dest) != before)
                throw new IOException("Контрольні суми не збігаються: " + dest);
            File.Replace(temp, dest, null);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    static byte[] Decode(BinaryReader reader, byte[] original)
    {
        int count = reader.ReadInt32();
        if (count <= 0 || count > 100000) throw new IOException("Помилка формату пакета.");
        using (var result = new MemoryStream())
        {
            for (int i = 0; i < count; i++)
            {
                byte kind = reader.ReadByte();
                int position = reader.ReadInt32(), length = reader.ReadInt32();
                if (position != result.Length || length <= 0 || result.Length + length > 100000000)
                    throw new IOException("Помилка розміру пакета.");
                if (kind == 1) result.Write(original, position, length);
                else if (kind == 0)
                {
                    byte[] literal = reader.ReadBytes(length);
                    if (literal.Length != length) throw new EndOfStreamException();
                    result.Write(literal, 0, length);
                }
                else throw new IOException("Невідома операція пакета.");
            }
            return result.ToArray();
        }
    }
}
