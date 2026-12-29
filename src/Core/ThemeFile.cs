// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace JAMThemeBuilder;

public static class ThemeFile
{
    private const int MaxBytes = 16 * 1024 * 1024;
    private static readonly JsonSerializerOptions Format = new() { WriteIndented = true };

    public static IReadOnlyList<string> Swatches { get; } = ["s1", "s2", "s3", "s4", "s5"];
    public static IReadOnlyList<string> Roles { get; } =
    [
        "appBackground", "navigationBackground", "surface", "alternateSurface", "elevatedSurface",
        "primaryText", "secondaryText", "navigationText", "disabledText", "decorativeBorder",
        "controlBorder", "selectedBorder", "focusIndicator", "navigationFocus", "primaryAction",
        "onPrimaryAction", "primaryHover", "onPrimaryHover", "primaryPressed", "onPrimaryPressed",
        "secondaryAction", "onSecondaryAction", "inputBackground", "inputText", "placeholder",
        "inputBorder", "selectedBackground", "selectedForeground", "linkText", "linkHover",
        "modalScrim", "graphicAccent", "successBackground", "successForeground", "warningBackground",
        "warningForeground", "errorBackground", "errorForeground", "informationBackground", "informationForeground"
    ];

    private static byte[] ReadBytes(FileStream file)
    {
        if (file.Length > MaxBytes)
            throw new InvalidDataException("Choose a JSON file no larger than 16 MiB.");
        var bytes = new byte[file.Length];
        file.ReadExactly(bytes);
        return bytes;
    }

    public static JsonObject Read(string path, out byte[] original, bool allowSingle = false)
    {
        FileAccessPolicy.RejectLink(path);
        using var file = File.OpenRead(path);
        original = ReadBytes(file);
        ReadOnlySpan<byte> json = original;
        if (json.StartsWith("\uFEFF"u8)) json = json[3..];
        try
        {
            // JsonNode decodes strings lazily. Check unknown metadata too, before adopting the document.
            var reader = new Utf8JsonReader(json);
            while (reader.Read())
                if (reader.TokenType is JsonTokenType.String or JsonTokenType.PropertyName)
                    _ = reader.GetString();
            var options = new JsonDocumentOptions { AllowDuplicateProperties = false };
            if (JsonNode.Parse(json, documentOptions: options) is not JsonObject root)
                throw new InvalidDataException("Expected a JSON object.");
            if (allowSingle && !root.ContainsKey("themes") && root.ContainsKey("swatches"))
                root = new JsonObject { ["themes"] = new JsonArray(root) };
            return CurrentFormat(root);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            throw new InvalidDataException($"Invalid JSON. {ex.Message}", ex);
        }
    }

    private static string Text(JsonObject obj, string key, string context, bool allowEmpty = false)
    {
        if (obj[key] is JsonValue v && v.TryGetValue<string>(out var text)
            && (allowEmpty || !string.IsNullOrWhiteSpace(text)))
            return text;
        throw new InvalidDataException($"{context} needs a text value for {key}.");
    }

    private static int Number(JsonObject obj, string key, string context)
    {
        if (obj[key] is JsonValue v && v.TryGetValue<int>(out var n) && n > 0) return n;
        throw new InvalidDataException($"{context} needs a positive whole number for {key}.");
    }

    private static void CheckSchema(JsonObject obj, string context)
    {
        if (obj.ContainsKey("schemaVersion") && Number(obj, "schemaVersion", context) != 2)
            throw new InvalidDataException($"{context} has an unsupported schemaVersion. Only 2 is supported when specified.");
    }

    public static void Validate(JsonObject collection)
    {
        CheckSchema(collection, "Collection");
        if (collection.ContainsKey("collectionVersion")) Text(collection, "collectionVersion", "Collection");
        if (collection["themes"] is not JsonArray themes)
            throw new InvalidDataException("Expected a themes array. Use Import for a single theme.");

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < themes.Count; i++)
        {
            var label = $"Theme {i + 1}";
            if (themes[i] is not JsonObject theme)
                throw new InvalidDataException($"{label} must be an object.");
            CheckSchema(theme, label);
            var id = Text(theme, "id", label);
            if (id.Trim() != id || !ids.Add(id))
                throw new InvalidDataException($"{label} needs a unique ID without leading or trailing spaces.");
            CheckTheme(theme, label);
        }
    }

    private static void CheckTheme(JsonObject theme, string label)
    {
        Text(theme, "name", label);
        Text(theme, "description", label, allowEmpty: true);
        Number(theme, "sourceOrder", label);
        if (Text(theme, "appearance", label) is not ("light" or "dark"))
            throw new InvalidDataException($"{label} appearance must be light or dark.");
        if (theme["swatches"] is not JsonObject colors || theme["roles"] is not JsonObject roles
            || theme["treatments"] is not JsonObject treatments)
            throw new InvalidDataException($"{label} needs swatches, roles and treatments objects.");
        foreach (string key in Swatches)
        {
            var hex = Text(colors, key, label);
            if (!ThemeFields.IsHex(hex))
                throw new InvalidDataException($"{label} needs a #RRGGBB color for {key}.");
        }
        foreach (string key in Roles)
        {
            if (Text(roles, key, label) is not ("s1" or "s2" or "s3" or "s4" or "s5"))
                throw new InvalidDataException($"{label} needs a swatch from s1 to s5 for {key}.");
        }
        foreach (string key in ThemeFields.Treatments)
            Text(treatments, key, label);
        if (treatments["scrimOpacity"] is not JsonValue v ||
            !(v.TryGetValue<double>(out var d) && d is >= 0 and <= 1 ||
              v.TryGetValue<int>(out var n) && n is 0 or 1 ||
              v.TryGetValue<decimal>(out var m) && m is >= 0 and <= 1))
            throw new InvalidDataException($"{label} needs a scrimOpacity between 0 and 1.");
    }

    public static JsonObject Merge(JsonObject current, JsonObject incoming, bool replace)
    {
        Validate(current);
        Validate(incoming);
        var result = current.DeepClone().AsObject();
        MergeMetadata(result, incoming);

        var themes = result["themes"]!.AsArray();
        var indexes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < themes.Count; i++)
            indexes.Add(themes[i]!["id"]!.GetValue<string>(), i);
        foreach (var theme in incoming["themes"]!.AsArray())
        {
            if (!indexes.TryGetValue(theme!["id"]!.GetValue<string>(), out int index))
                themes.Add(theme.DeepClone());
            else if (replace)
                themes[index] = theme.DeepClone();
        }
        Validate(result);
        return result;
    }

    internal static void MergeMetadata(JsonObject result, JsonObject incoming)
    {
        foreach (var (key, value) in incoming)
        {
            if (key is "themes" or "collectionVersion" or "schemaVersion") continue;
            if (!result.TryGetPropertyValue(key, out var old)) result[key] = value?.DeepClone();
            else if (!JsonNode.DeepEquals(old, value))
                throw new InvalidDataException("Collection metadata conflicts. Use Open to work on that file separately.");
        }
    }

    // Validate before removing legacy fields. Keep the original file bytes for conflict
    // detection and leave caller-owned documents and nested metadata untouched.
    private static JsonObject CurrentFormat(JsonObject document)
    {
        Validate(document);
        static bool HasVersion(JsonObject obj) => obj.ContainsKey("schemaVersion") || obj.ContainsKey("collectionVersion");
        static void RemoveVersions(JsonObject obj)
        {
            obj.Remove("schemaVersion");
            obj.Remove("collectionVersion");
        }

        if (!HasVersion(document) && !document["themes"]!.AsArray().Any(t => HasVersion(t!.AsObject())))
            return document;

        var copy = document.DeepClone().AsObject();
        RemoveVersions(copy);
        foreach (var theme in copy["themes"]!.AsArray()) RemoveVersions(theme!.AsObject());
        return copy;
    }

    internal static byte[] Serialize(JsonObject document)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(CurrentFormat(document), Format);
        if (bytes.Length > MaxBytes)
            throw new InvalidDataException("The collection exceeds 16 MiB. Export individual themes or reduce its size.");

        return bytes;
    }

    public static byte[] Save(string path, JsonObject document, byte[]? expected)
    {
        var bytes = Serialize(document);
        string target = Path.GetFullPath(path);
        FileAccessPolicy.RejectLink(target);
        string temp = Path.Combine(Path.GetDirectoryName(target)!, Path.GetRandomFileName());
        bool created = false;
        try
        {
            using (var output = FileAccessPolicy.CreateTemporary(temp))
            {
                created = true;
                output.Write(bytes);
                output.Flush(flushToDisk: true);
            }
            if (expected is null)
                File.Move(temp, target);
            else
            {
                // Windows enforces the sharing flags. Unix permits renames of open files,
                // so check the snapshot as close to the replacement as possible.
                FileAccessPolicy.RejectLink(target);
                if (!OperatingSystem.IsWindows() && (File.GetAttributes(target) & FileAttributes.ReadOnly) != 0)
                    throw new UnauthorizedAccessException("This file is read-only. Save As a different file.");
                using var existing = File.Open(target, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                if (!expected.AsSpan().SequenceEqual(ReadBytes(existing)))
                    throw new IOException("This file has changed on disk. Save As a different file to keep your edits.");
                File.Replace(temp, target, null);
            }
            created = false;
            return bytes;
        }
        finally
        {
            if (created) File.Delete(temp);
        }
    }
}
