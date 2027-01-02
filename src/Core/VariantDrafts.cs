// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using System;
using System.IO;

namespace JAMThemeBuilder;

// Only the inspector owns the active draft. Keep its counterpart intact,
// including incomplete input and the last usable preview colors.
internal sealed class VariantDrafts
{
    internal ThemeDraft? Other { get; private set; }
    internal int OtherIndex { get; private set; } = -1;

    internal void Reset(CollectionSession session, int index, ThemeDraft? active)
    {
        Other = null;
        OtherIndex = -1;
        if (index < 0 || index >= session.Themes.Count || active?.LinkedId == null) return;
        foreach (var (first, second) in ThemeLinks.Groups(session.Themes))
        {
            if (second is not int partner || first != index && partner != index) continue;
            OtherIndex = first == index ? partner : first;
            Other = Finish(session, OtherIndex);
            return;
        }
    }

    internal bool OtherPending(CollectionSession session) => Other?.HasChanges(session, OtherIndex) == true;

    internal bool CanCompare(ThemeDraft active) => Other != null &&
        ThemeLinks.Same(active.LinkedId, Other["id"]) && ThemeLinks.Same(Other.LinkedId, active["id"]) &&
        active["appearance"] != Other["appearance"];

    internal ThemeDraft Switch(int index, ThemeDraft active)
    {
        if (!CanCompare(active)) throw new InvalidOperationException("Choose a linked light and dark pair.");
        var next = Other!;
        Other = active;
        OtherIndex = index;
        return next;
    }

    internal ThemeDraft Finish(CollectionSession session, int index) =>
        new(session.Themes[index]!.DeepClone().AsObject());

    internal CollectionSession ThemeCopy(CollectionSession session, int index, ThemeDraft active)
    {
        if (!CanCompare(active)) throw new InvalidDataException("The theme pair changed.");
        var copy = session.ThemeCopy(index, active, includePartner: true);
        copy.Themes[1] = Other!.Snapshot();
        ThemeFile.Validate(copy.Document);
        return copy;
    }

    internal void ApplyBoth(CollectionSession session, int index, ThemeDraft active)
    {
        if (!CanCompare(active)) throw new InvalidDataException("The theme pair changed.");
        session.ApplyPair(index, active, OtherIndex, Other!);
    }
}

internal sealed partial class CollectionSession
{
    // Apply clones the document before changing it. Publish only after both
    // edits succeed so a validation failure cannot commit half of a pair.
    internal void ApplyPair(int index, ThemeDraft active, int otherIndex, ThemeDraft other)
    {
        var candidate = new CollectionSession { Document = Document };
        active.Apply(candidate, index);
        other.Apply(candidate, otherIndex);
        Document = candidate.Document;
        Dirty |= candidate.Dirty;
    }
}
