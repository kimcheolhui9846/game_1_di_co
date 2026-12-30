using System;
using System.Globalization;
using Reorder;

internal static class SettingsTests
{
    public static void Run()
    {
        RejectsInvalidStoredSettings();
        EditsDraftAndCancelsWithoutSaving();
        AppliesAndReloadsWithInvariantFormat();
        KeepsFailedDraftForRetryOrCancel();
        FitsWindowWithinDesktopMargins();
        Console.WriteLine("PASS game settings: defaults, draft editing, persistence, failed saves and display size");
    }

    private static void RejectsInvalidStoredSettings()
    {
        int writes = 0;
        bool Save(string _)
        {
            writes++;
            return true;
        }

        string[] invalid =
        {
            null, "", "junk", "2:80:1:1:2", "1:85:1:1:2", "1:110:1:1:2", "1:-10:1:1:2",
            "1:80:2:1:2", "1:80:1:True:2", "1:80:1:1:3", "1:80:1:1:-1", "1:80:1:1",
            "1:80:1:1:2:0", "1:080:1:1:2", "1:+80:1:1:2", "1:80:1:1:2\0", "1:80:1:1:2\n"
        };
        for (int index = 0; index < invalid.Length; index++)
        {
            var settings = new GameSettings(() => invalid[index], Save);
            CheckDefaults(settings, "invalid stored settings case " + index);
        }
        CheckDefaults(new GameSettings(() => throw new InvalidOperationException(), Save),
            "read exception");
        Check(writes == 0, "invalid and missing values are never overwritten at load");
    }

    private static void EditsDraftAndCancelsWithoutSaving()
    {
        int writes = 0;
        var settings = new GameSettings(() => "1:60:1:1:1", _ =>
        {
            writes++;
            return true;
        });
        Check(settings.HasSaved && settings.Volume == 60 && settings.Muted && settings.Fullscreen,
            "load all fields");
        settings.Step(-1);
        settings.Adjust(-1);
        settings.Select(3);
        Check(settings.Row == 0 && settings.Volume == 60 && !settings.Apply() && writes == 0,
            "closed inputs are inert");

        settings.Open();
        Check(settings.IsOpen && settings.Row == 0, "open selects first row");
        settings.Adjust(0);
        settings.Adjust(2);
        settings.Step(int.MinValue);
        settings.Select(4);
        settings.Select(-1);
        Check(settings.Volume == 60 && settings.Row == 0, "invalid directions are inert");
        for (int i = 0; i < 7; i++)
            settings.Adjust(-1);
        Check(settings.Volume == 0, "volume clamps at zero");
        for (int i = 0; i < 11; i++)
            settings.Adjust(1);
        Check(settings.Volume == 100, "volume clamps at one hundred");

        settings.Step(-1);
        Check(settings.Row == 3, "previous row wraps to resolution");
        settings.Adjust(-1);
        Check(settings.Resolution == 0 && settings.Width == 1280 && settings.Height == 720, "resolution moves left");
        settings.Adjust(-1);
        Check(settings.Resolution == 2 && settings.Width == 1920 && settings.Height == 1080, "resolution wraps left");
        settings.Adjust(1);
        Check(settings.Resolution == 0, "resolution wraps right");
        settings.Step(1);
        Check(settings.Row == 0, "next row wraps to volume");

        settings.Step(1);
        settings.Adjust(-1);
        Check(!settings.Muted && settings.Volume == 100, "mute toggles separately from volume");
        settings.Select(2);
        Check(settings.Row == 2, "select focuses the requested row");
        settings.Adjust(1);
        Check(!settings.Fullscreen, "fullscreen toggles");
        settings.Cancel();
        Check(!settings.IsOpen && settings.HasSaved && writes == 0 && settings.Volume == 60 && settings.Muted && settings.Fullscreen
            && settings.Resolution == 1 && settings.Width == 1600 && settings.Height == 900,
            "cancel restores committed settings");
        settings.Open();
        Check(settings.Row == 0 && settings.Volume == 60, "reopen restores committed draft and resets row");
    }

    private static void AppliesAndReloadsWithInvariantFormat()
    {
        string stored = null;
        int writes = 0;
        var settings = new GameSettings(() => stored, value =>
        {
            stored = value;
            writes++;
            return true;
        });
        settings.Open();
        settings.Adjust(-1);
        settings.Step(1);
        settings.Adjust(1);
        settings.Step(1);
        settings.Adjust(-1);
        settings.Step(1);
        settings.Adjust(1);
        Check(writes == 0 && !settings.HasSaved, "editing never persists");

        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-SA");
            Check(settings.Apply() && !settings.IsOpen && settings.HasSaved && !settings.SaveFailed, "apply succeeds and closes");
            Check(stored == "1:90:1:1:1" && writes == 1, "apply writes one canonical record");
            var reloaded = new GameSettings(() => stored, UnexpectedSave);
            Check(reloaded.HasSaved && reloaded.Volume == 90 && reloaded.Muted && reloaded.Fullscreen
                && reloaded.Resolution == 1 && reloaded.Width == 1600 && reloaded.Height == 900,
                "applied fields reload together under another culture");
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
        Check(!settings.Apply() && writes == 1, "duplicate apply does not persist again");
    }

    private static void KeepsFailedDraftForRetryOrCancel()
    {
        string stored = "1:40:0:0:0";
        int attempts = 0;
        var settings = new GameSettings(() => stored, value =>
        {
            attempts++;
            if (attempts == 1)
                return false;
            if (attempts == 2)
                throw new InvalidOperationException();
            stored = value;
            return true;
        });
        settings.Open();
        settings.Adjust(1);
        Check(!settings.Apply() && settings.IsOpen && settings.SaveFailed && settings.HasSaved
            && settings.Volume == 50 && stored == "1:40:0:0:0", "save rejection keeps draft and stored data");
        settings.Cancel();
        Check(!settings.IsOpen && !settings.SaveFailed && settings.Volume == 40 && attempts == 1,
            "cancel after failed save restores committed settings");

        settings.Open();
        settings.Adjust(-1);
        Check(!settings.Apply() && settings.IsOpen && settings.SaveFailed && settings.Volume == 30,
            "save exception keeps draft open");
        Check(settings.Apply() && !settings.IsOpen && !settings.SaveFailed && stored == "1:30:0:0:0" && attempts == 3,
            "retry persists the retained draft");
    }

    private static void FitsWindowWithinDesktopMargins()
    {
        var settings = new GameSettings(() => "1:100:0:0:2", UnexpectedSave);
        CheckSize(settings, 2560, 1440, 1920, 1080, "larger desktop does not enlarge target");
        CheckSize(settings, 1920, 1080, 1776, 999, "height-limited desktop retains window margins and ratio");
        CheckSize(settings, 1600, 1400, 1568, 882, "width-limited desktop retains window margins and ratio");
        CheckSize(settings, 0, 0, 1280, 720, "missing desktop metrics use fallback cap");
        CheckSize(settings, 1024, 0, 992, 558, "fallback still respects available desktop width");
        CheckSize(settings, 32, 80, 16, 9, "tiny known desktop yields a positive 16:9 window");

        settings.Open();
        settings.Step(1);
        settings.Step(1);
        settings.Adjust(1);
        CheckSize(settings, 1024, 768, 1920, 1080, "fullscreen returns the selected render target");
    }

    private static void CheckDefaults(GameSettings settings, string label)
    {
        Check(!settings.HasSaved && !settings.IsOpen && !settings.SaveFailed && settings.Volume == 100
            && !settings.Muted && !settings.Fullscreen && settings.Resolution == 0
            && settings.Width == 1280 && settings.Height == 720, label + " uses defaults");
    }

    private static void CheckSize(GameSettings settings, int desktopWidth, int desktopHeight,
        int expectedWidth, int expectedHeight, string label)
    {
        settings.DisplaySize(desktopWidth, desktopHeight, out int width, out int height);
        Check(width == expectedWidth && height == expectedHeight, label);
    }

    private static bool UnexpectedSave(string _) => throw new Exception("Unexpected settings write.");

    private static void Check(bool condition, string label)
    {
        if (!condition)
            throw new InvalidOperationException(label);
    }
}
