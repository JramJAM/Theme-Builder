// SPDX-FileCopyrightText: 2026 JramJAM
// SPDX-License-Identifier: LicenseRef-MIT-Plus-Commons-Clause-1.0
using Gtk;
using static Gdk.ModifierType;
using static JAMThemeBuilder.Controls;

namespace JAMThemeBuilder;

internal sealed partial class MainWindow
{
    internal Gtk.Window? LicenseWindow { get; private set; }

    private void WatchCorner(Widget client)
    {
        var threshold = client.GetSettings().GtkDndDragThreshold;
        var click = new CornerClick(threshold, threshold);
        var mouse = GestureClick.New();
        mouse.Button = 1;
        mouse.PropagationPhase = PropagationPhase.Capture;

        // Coordinates stay relative to the client, even when the editor scrolls.
        bool Eligible()
        {
            var input = mouse.GetCurrentEvent();
            // Exclude desktop lock states and private backend bits (e.g. X11 Num Lock).
            const Gdk.ModifierType relevant = (Gdk.ModifierType)Gdk.Constants.MODIFIER_MASK & ~(Button1Mask | LockMask);
            return input != null && !input.GetPointerEmulated() &&
                input.GetDevice()?.Source == Gdk.InputSource.Mouse &&
                (input.GetModifierState() & relevant) == ShiftMask;
        }

        mouse.OnPressed += (_, e) =>
        {
            if (click.Press(e.X, e.Y, Eligible())) mouse.SetState(EventSequenceState.Claimed);
        };
        mouse.OnUpdate += (_, _) =>
        {
            if (!click.Pending) return;
            if (mouse.GetPoint(null, out double x, out double y)) click.Move(x, y, Eligible());
            else click.Cancel();
        };
        mouse.OnReleased += (_, e) =>
        {
            if (click.Release(e.X, e.Y, Eligible())) ShowLicense();
        };
        mouse.OnCancel += (_, _) => click.Cancel();
        mouse.OnUnpairedRelease += (_, _) => click.Cancel();
        client.AddController(mouse);

        // Observe intervening input before shortcuts or child widgets consume it.
        var keys = EventControllerKey.New();
        keys.PropagationPhase = PropagationPhase.Capture;
        keys.OnKeyPressed += (_, e) =>
        {
            if (e.Keyval is not (Gdk.Constants.KEY_Shift_L or Gdk.Constants.KEY_Shift_R)) click.Cancel();
            return false;
        };
        Window.AddController(keys);
        var events = EventControllerLegacy.New();
        events.PropagationPhase = PropagationPhase.Capture;
        events.OnEvent += (_, _) =>
        {
            if (click.Pending && events.GetCurrentEvent()?.GetEventType() is not
                (Gdk.EventType.MotionNotify or Gdk.EventType.ButtonRelease or Gdk.EventType.KeyPress))
                click.Cancel();
            return false;
        };
        Window.AddController(events);
        Window.OnNotify += (_, e) =>
        {
            if (click.Pending && e.Pspec.GetName() == "is-active" && !Window.IsActive) click.Cancel();
        };
        Window.OnUnmap += (_, _) => click.Cancel();
    }

    internal void ShowLicense()
    {
        if (LicenseWindow != null) return;
        var dialog = LicenseWindow = Gtk.Window.New();
        dialog.Title = "JAM Theme Builder — License";
        dialog.TransientFor = Window;
        PaletteStyle.DimParent(dialog, Window);
        dialog.DestroyWithParent = true;
        dialog.Modal = true;
        dialog.Resizable = true;
        dialog.SetDefaultSize(646, 520);
        dialog.SetSizeRequest(380, 300);
        dialog.OnUnrealize += (_, _) => LicenseWindow = null;

        var body = Column(12).Inset(18);
        dialog.Child = body;
        body.Append(Text("License", "title-2"));
        var document = TextView.New();
        document.Editable = false;
        document.WrapMode = WrapMode.WordChar;
        document.Buffer!.Text = LicenseDocument.Text;
        document.Buffer.GetStartIter(out var start);
        document.Buffer.PlaceCursor(start);
        var scroll = Scroll(document);
        scroll.HscrollbarPolicy = PolicyType.Never;
        body.Append(scroll);
        var notice = Text("GirCore notice in app/licenses/gircore/LICENSE.txt");
        notice.Wrap = true;
        notice.WrapMode = Pango.WrapMode.WordChar;
        body.Append(notice);
        var close = Command("Close", dialog.Close);
        close.Halign = Align.End;
        body.Append(close);
        var keys = EventControllerKey.New();
        keys.PropagationPhase = PropagationPhase.Capture;
        keys.OnKeyPressed += (_, e) =>
        {
            if (e.Keyval != Gdk.Constants.KEY_Escape) return false;
            dialog.Close();
            return true;
        };
        dialog.AddController(keys);
        dialog.Present();
    }
}
