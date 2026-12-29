// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Gtk;
using static JAMThemeBuilder.Controls;

namespace JAMThemeBuilder;

internal sealed partial class MainWindow
{
    internal readonly MenuButton DraftOptions = MenuButton.New();
    internal PopoverMenu ThemeMenu { get; private set; } = null!;
    private int menuIndex;

    private void BuildThemeMenus()
    {
        DraftOptions.IconName = "view-more-symbolic";
        DraftOptions.Valign = Align.Center;
        DraftOptions.TooltipText = "Theme options for the current draft";
        AccessibleName(DraftOptions, "Theme options");
        DraftOptions.SetPopover(OptionsMenu(() => creating ? Session.Themes.Count : index));

        ThemeMenu = OptionsMenu(() => menuIndex);
        ThemeMenu.SetParent(sidebar);
        ThemeMenu.HasArrow = false;
        var click = GestureClick.New();
        click.Button = 0;
        click.PropagationPhase = PropagationPhase.Capture;
        click.OnPressed += (_, e) =>
        {
            bool context = click.GetCurrentButton() == 3;
            if (!context)
            {
                if (!editing) return;
                // Let the linked-version button receive the click in a clean editor.
                for (var hit = Themes.Pick(e.X, e.Y, PickFlags.Default); hit != null && hit != Themes; hit = hit.GetParent())
                    if (hit is Button) return;
            }
            click.SetState(EventSequenceState.Claimed);
            if (context && Themes.GetRowAtY((int)e.Y) is { } row)
                ShowThemeOptions(row, e.X, e.Y);
        };
        Themes.AddController(click);
    }

    internal bool ShowThemeOptions(ListBoxRow row, double? x = null, double? y = null)
    {
        if (busy || !row.GetMapped() || !row.ComputeBounds(sidebar, out var bounds)) return false;
        menuIndex = themeSidebar.Rows[row.GetIndex()].Index;
        using var rect = new Gdk.Rectangle
        {
            X = (int)(bounds.GetX() + bounds.GetWidth() / 2),
            Y = (int)(bounds.GetY() + bounds.GetHeight() / 2),
            Width = 1, Height = 1
        };
        if (x != null && y != null && Themes.ComputeBounds(sidebar, out var list))
        {
            rect.X = (int)(list.GetX() + x.Value);
            rect.Y = (int)(list.GetY() + y.Value);
        }
        ThemeMenu.SetPointingTo(rect);
        ThemeMenu.Popup();
        return true;
    }

    private PopoverMenu OptionsMenu(Func<int> target)
    {
        var choices = Gio.Menu.New();
        var actions = Gio.SimpleActionGroup.New();
        void Add(string name, string label, bool export)
        {
            choices.Append(label, "theme." + name);
            var action = Gio.SimpleAction.New(name, null);
            action.OnActivate += (_, _) => Run(async () =>
            {
                var copy = OptionSnapshot(target(), includePartner: !export);
                if (export)
                {
                    fileAction = StatusAction.Export;
                    await WriteCopy(true, 0, copy);
                    return;
                }
                fileAction = StatusAction.Appearance;
                Appearance.Library.Apply(copy);
                string message = Appearance.HighContrast
                    ? "Theme selected. System high contrast is active."
                    : $"Applied {Appearance.Library.CurrentName}";
                Feedback.Completed(message, StatusAction.Appearance);
            });
            actions.AddAction(action);
        }
        Add("apply", "Apply to Theme Builder", false);
        Add("export", "Export theme…", true);
        var menu = PopoverMenu.NewFromModel(choices);
        menu.InsertActionGroup("theme", actions);
        return menu;
    }

    // A new variation has no row yet. Its source row still refers to the original.
    internal CollectionSession OptionSnapshot(int target, bool includePartner = false) =>
        Session.ThemeCopy(target, editing && target == (creating ? Session.Themes.Count : index) ? draft : null,
            includePartner);
}
