using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ThemesBuilder;

// Bind files to rows independently of user-editable IDs, including across renames.
internal sealed class ThemeLibrary(string folder)
{
    private const string Metadata = ".themes-builder.metadata";
    private const string TransactionPrefix = ".themes-save-";
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
    private readonly Dictionary<string, Entry> originals = new(Names);
    private sealed record Entry(JsonObject Value, byte[] Bytes);
    public string Folder { get; } = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
    public List<string?> Files { get; } = [];
    public List<string> Issues { get; } = [];

    private string Target(string file) => Path.Combine(Folder, file);

    private IEnumerable<string> Inventory()
    {
        foreach (var path in Directory.EnumerateFiles(Folder))
            if (Names.Equals(Path.GetExtension(path), ".json") || Names.Equals(Path.GetFileName(path), Metadata))
                yield return Path.GetFileName(path);
    }

    private static void CheckPath(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Choose a regular folder and files without links.");
    }

    private bool HasRecovery => Directory.EnumerateDirectories(Folder, TransactionPrefix + "*").Any();

    public JsonObject Load()
    {
        var document = ThemeFile.Collection();
        if (!Directory.Exists(Folder))
        {
            if (File.Exists(Folder)) throw new IOException("Choose a folder for the theme library.");
            return document;
        }
        CheckPath(Folder);
        if (HasRecovery)
            Issues.Add("A save is in progress or was interrupted. Check the .themes-save- folder before reloading.");
        foreach (var name in Inventory().Order(Names))
        {
            try
            {
                string path = Target(name);
                CheckPath(path);
                var value = ThemeFile.ReadObject(path, out var bytes);
                if (value.ContainsKey("themes"))
                    throw new InvalidDataException("Move combined files outside the library and use Import.");
                var check = ThemeFile.Collection();
                if (Names.Equals(name, Metadata))
                {
                    check = value.DeepClone().AsObject();
                    check["themes"] = new JsonArray();
                }
                else check["themes"]!.AsArray().Add(value.DeepClone());
                ThemeFile.Validate(check);
                if (!originals.TryAdd(name, new Entry(value, bytes)))
                    throw new InvalidDataException("Filename differs only in capitalization.");
                if (Names.Equals(name, Metadata)) document = check;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                Issues.Add($"{name} — {ex.Message}");
            }
        }

        var groups = originals.Where(pair => !Names.Equals(pair.Key, Metadata))
            .GroupBy(pair => pair.Value.Value["id"]!.ToString(), Names);
        foreach (var group in groups)
        {
            if (group.Count() > 1)
                Issues.Add($"Duplicate ID {group.Key} — {string.Join(", ", group.Select(p => p.Key))}");
            else Files.Add(group.First().Key);
        }
        Files.Sort((a, b) =>
        {
            int order = originals[a!].Value["sourceOrder"]!.GetValue<int>()
                .CompareTo(originals[b!].Value["sourceOrder"]!.GetValue<int>());
            return order != 0 ? order : Names.Compare(a, b);
        });
        foreach (var name in Files)
            document["themes"]!.AsArray().Add(originals[name!].Value.DeepClone());
        return document;
    }

    private static string Allocate(string id, HashSet<string> reserved)
    {
        // IDs are metadata, never paths. A prefix also avoids Windows device names.
        string slug = Regex.Replace(id, "[^A-Za-z0-9_-]+", "-").Trim('-');
        string stem = "theme-" + (slug.Length == 0 ? "new" : slug[..Math.Min(64, slug.Length)]);
        string name = stem + ".json";
        for (int n = 2; !reserved.Add(name); n++) name = $"{stem}-{n}.json";
        return name;
    }

    private void CheckSnapshot()
    {
        if (HasRecovery || !new HashSet<string>(originals.Keys, Names).SetEquals(Inventory()))
            throw Changed();
        foreach (var (name, entry) in originals)
        {
            var path = Target(name);
            CheckPath(path);
            if (!Matches(path, entry.Bytes)) throw Changed();
        }
    }

    private static IOException Changed() =>
        new("Library files changed on disk. Export your edits elsewhere before reloading the folder.");

    private static bool Matches(string path, byte[] bytes)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length != bytes.Length) return false;
        var actual = new byte[bytes.Length];
        stream.ReadExactly(actual);
        return bytes.AsSpan().SequenceEqual(actual);
    }

    public void Save(JsonObject document)
    {
        if (Issues.Count > 0) throw new InvalidDataException("Fix the reported library problems and reload first.");
        ThemeFile.Validate(document);
        var themes = document["themes"]!.AsArray();
        var names = new HashSet<string>(originals.Keys, Names);
        var rows = new List<string>();
        var next = new Dictionary<string, Entry>(Names);
        void Include(string name, JsonObject value)
        {
            next[name] = originals.TryGetValue(name, out var old) && JsonNode.DeepEquals(old.Value, value)
                ? old : new Entry(value.DeepClone().AsObject(), ThemeFile.Encode(value));
        }
        for (int i = 0; i < themes.Count; i++)
        {
            var theme = themes[i]!.AsObject();
            string file = Files[i] ?? Allocate(theme["id"]!.ToString(), names);
            Include(file, theme);
            rows.Add(file);
        }
        var metadata = new JsonObject();
        foreach (var (key, value) in document)
            if (key != "themes") metadata[key] = value?.DeepClone();
        if (metadata.Count > 2 || metadata["collectionVersion"]!.ToString() != "2.0.0" || originals.ContainsKey(Metadata))
            Include(Metadata, metadata);

        if (originals.Count == 0) Directory.CreateDirectory(Folder);
        CheckPath(Folder);
        using var guard = new FileStream(Target(".themes-builder.lock"), FileMode.CreateNew, FileAccess.Write,
            FileShare.None, 1, FileOptions.DeleteOnClose);
        CheckSnapshot();
        var changes = next.Keys.Union(originals.Keys, Names)
            .Where(name => next.GetValueOrDefault(name) != originals.GetValueOrDefault(name)).ToList();
        if (changes.Count > 0) Commit(changes, next);
        originals.Clear();
        foreach (var pair in next) originals.Add(pair.Key, pair.Value);
        Files.Clear();
        Files.AddRange(rows);
    }

    // Stage everything before changing live paths. Keep backups until every replacement succeeds.
    private void Commit(List<string> changes, Dictionary<string, Entry> next)
    {
        var work = Directory.CreateDirectory(Target(TransactionPrefix + Guid.NewGuid().ToString("N")));
        string Before(string name) => Path.Combine(work.FullName, name + ".before");
        string After(string name) => Path.Combine(work.FullName, name + ".after");
        var applied = new Stack<string>();
        try
        {
            foreach (var name in changes)
            {
                if (!next.TryGetValue(name, out var entry)) continue;
                using var stream = new FileStream(After(name), FileMode.CreateNew, FileAccess.Write, FileShare.None);
                stream.Write(entry.Bytes);
                stream.Flush(true);
            }
            foreach (var name in changes)
            {
                var file = Target(name);
                if (!originals.TryGetValue(name, out var old))
                    File.Move(After(name), file);
                else
                {
                    CheckPath(file);
                    if (!Matches(file, old.Bytes)) throw Changed();
                    if (next.ContainsKey(name)) File.Replace(After(name), file, Before(name));
                    else File.Move(file, Before(name));
                }
                applied.Push(name);
                if (old != null && !Matches(Before(name), old.Bytes)) throw Changed();
            }
            if (!new HashSet<string>(next.Keys, Names).SetEquals(Inventory()) ||
                next.Any(pair => !Matches(Target(pair.Key), pair.Value.Bytes))) throw Changed();
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            try
            {
                foreach (var name in applied)
                {
                    string file = Target(name);
                    if (next.TryGetValue(name, out var entry))
                    {
                        if (!Matches(file, entry.Bytes)) throw Changed();
                        File.Move(file, After(name));
                    }
                    if (originals.ContainsKey(name)) File.Move(Before(name), file);
                }
            }
            catch (Exception rollback) when (rollback is IOException or UnauthorizedAccessException)
            {
                throw new IOException($"Save interrupted. Keep the recovery files in {work.FullName}. {rollback.Message}", failure);
            }
            foreach (var name in changes) File.Delete(After(name));
            work.Delete();
            throw;
        }

        try
        {
            foreach (var name in applied) File.Delete(Before(name));
            work.Delete();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Issues.Add($"Changes saved. Check remaining backup files in {work.Name}. {ex.Message}");
        }
    }
}
