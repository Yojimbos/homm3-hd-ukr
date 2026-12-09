using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

static class Verify
{
    static string Hash(string path)
    {
        using (var sha = SHA256.Create())
        using (var stream = File.OpenRead(path))
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    static void Fails(Action action)
    {
        try { action(); }
        catch (IOException) { return; }
        throw new Exception("An expected error was not reported.");
    }

    static int Main(string[] args)
    {
        var asm = Assembly.GetExecutingAssembly();
        string root = args[0];
        string game = args[1];
        string store = Path.Combine(root, "backup");
        var patch = new Patch(store, asm);
        string[][] rows = File.ReadAllLines(args[2]).Skip(1).Select(x => x.Split('\t')).ToArray();
        Action<int> verify = index => {
            foreach (string[] row in rows)
                Require(Hash(Path.Combine(game, row[0])) == row[index], row[0]);
            Require(File.ReadAllText(Path.Combine(game, "test-save.cgm")) == "fixture save", "save changed");
        };
        Require(Setup.LibraryGames(root).Single() == game, "Steam VDF detection");
        Fails(() => patch.Install(root));
        verify(1);
        string locked = Path.Combine(game, rows[5][0]);
        using (File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.Read))
            Fails(() => patch.Install(game));
        verify(1);
        patch.Install(game);
        verify(2);
        patch.Install(game);
        verify(2);
        string target = Path.Combine(game, rows[0][0]);
        string backup = Path.Combine(store, "Originals", rows[0][0]);
        byte[] localized = File.ReadAllBytes(target);
        File.WriteAllText(target, "Steam update fixture");
        Fails(() => patch.Remove());
        Require(File.ReadAllText(target) == "Steam update fixture" && Hash(backup) == rows[0][1], "conflict overwritten");
        File.WriteAllBytes(target, localized);
        byte[] stock = File.ReadAllBytes(backup);
        File.WriteAllText(backup, "damaged backup fixture");
        Fails(() => patch.Remove());
        verify(2);
        File.WriteAllBytes(backup, stock);
        File.WriteAllBytes(Path.Combine(game, rows[1][0]), File.ReadAllBytes(Path.Combine(store, "Originals", rows[1][0])));
        patch.Install(game);
        verify(2);
        patch.Remove();
        verify(1);
        patch.Remove();
        Console.WriteLine("PASS: Steam discovery, incompatible folder, locked-file rollback, install, reinstall, conflict, corrupt backup, partial recovery, uninstall and save preservation.");
        return 0;
    }
}
