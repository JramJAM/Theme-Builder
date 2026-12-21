// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System.Text.Json.Nodes;

namespace JAMThemeBuilder;

internal static class TestCollection
{
    internal static JsonObject Create()
    {
        var session = new CollectionSession();
        for (int i = 1; i <= 22; i++)
        {
            var theme = session.Create(-1);
            theme["id"] = $"test-theme-{i}";
            theme["name"] = $"Test Theme {i}";
            theme["swatches"]!["s3"] = $"#3366{i:X2}";
            session.Themes.Add(theme);
        }
        return session.Document;
    }
}
