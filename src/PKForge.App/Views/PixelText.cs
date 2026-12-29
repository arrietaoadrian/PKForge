using Microsoft.Maui.Handlers;
using PKForge.Chrome;

namespace PKForge.App.Views;

/// <summary>
/// The MAUI text in the pixel look: labels, buttons and fields draw the pixel face without
/// smoothing, like the painted screens do, so each of its pixels lands crisp.
/// </summary>
public static class PixelText
{
    private static bool _registered;

    /// <summary>Hooks the text handlers once (called from MauiProgram).</summary>
    public static void Register()
    {
        if (_registered) return;
        _registered = true;
        LabelHandler.Mapper.AppendToMapping(nameof(PixelText), (h, _) => Crisp(h.PlatformView));
        ButtonHandler.Mapper.AppendToMapping(nameof(PixelText), (h, _) => Crisp(h.PlatformView));
        EntryHandler.Mapper.AppendToMapping(nameof(PixelText), (h, _) => Crisp(h.PlatformView));
        EditorHandler.Mapper.AppendToMapping(nameof(PixelText), (h, _) => Crisp(h.PlatformView));
        // Spanish for the native MAUI labels and buttons (the painted screens translate in Loc.T).
        LabelHandler.Mapper.AppendToMapping("SpanishText", (h, view) =>
        {
            if (view is Label { FormattedText: null }) Localize(h.PlatformView);
        });
        LabelHandler.Mapper.AppendToMapping(nameof(Label.Text), (h, view) =>
        {
            if (view is Label { FormattedText: null }) Localize(h.PlatformView);
        });
        ButtonHandler.Mapper.AppendToMapping("SpanishText", (h, _) => Localize(h.PlatformView));
        ButtonHandler.Mapper.AppendToMapping(nameof(Button.Text), (h, _) => Localize(h.PlatformView));
        EntryHandler.Mapper.AppendToMapping(nameof(Entry.Placeholder), (h, _) => LocalizeHint(h.PlatformView));
        EditorHandler.Mapper.AppendToMapping(nameof(Editor.Placeholder), (h, _) => LocalizeHint(h.PlatformView));
    }

    private static void Localize(Android.Widget.TextView? view)
    {
        if (view?.Text is not { Length: > 0 } text) return;
        var spanish = Loc.T(text);
        if (!string.Equals(spanish, text, StringComparison.Ordinal)) view.Text = spanish;
    }

    private static void LocalizeHint(Android.Widget.TextView? view)
    {
        if (view?.Hint is not { Length: > 0 } hint) return;
        var spanish = Loc.T(hint);
        if (!string.Equals(spanish, hint, StringComparison.Ordinal)) view.Hint = spanish;
    }

    private static void Crisp(Android.Widget.TextView? view)
    {
        if (view is null || !PixelArt.On) return;
        view.PaintFlags &= ~(Android.Graphics.PaintFlags.AntiAlias | Android.Graphics.PaintFlags.SubpixelText);
    }
}
