using System;
using System.Globalization;

namespace Reorder
{
    internal sealed class GameSettings
    {
        private const int MaxVolume = 100;
        private const int VolumeStep = 10;
        private const int RowCount = 4;
        private const int WidthMargin = 32;
        private const int HeightMargin = 80;
        private const int AspectWidth = 16;
        private const int AspectHeight = 9;
        private const string FormatVersion = "1";
        private static readonly int[] ResolutionWidths = { 1280, 1600, 1920 };

        private struct Values
        {
            internal int Volume;
            internal bool Muted;
            internal bool Fullscreen;
            internal int Resolution;
        }

        private readonly Func<string, bool> save;
        private Values committed;
        private Values draft;
        private Values Current => IsOpen ? draft : committed;

        internal GameSettings(Func<string> read, Func<string, bool> save)
        {
            this.save = save;
            committed = new Values { Volume = MaxVolume };
            if (TryParse(ReadSaved(read), out Values loaded))
            {
                committed = loaded;
                HasSaved = true;
            }
        }

        internal int Volume => Current.Volume;
        internal bool Muted => Current.Muted;
        internal bool Fullscreen => Current.Fullscreen;
        internal int Resolution => Current.Resolution;
        internal int Width => ResolutionWidths[Resolution];
        internal int Height => Width / AspectWidth * AspectHeight;
        internal bool HasSaved { get; private set; }
        internal bool IsOpen { get; private set; }
        internal int Row { get; private set; }
        internal bool SaveFailed { get; private set; }

        internal void Open()
        {
            draft = committed;
            Row = 0;
            SaveFailed = false;
            IsOpen = true;
        }

        internal void Cancel()
        {
            SaveFailed = false;
            IsOpen = false;
        }

        internal void Select(int row)
        {
            if (IsOpen && row >= 0 && row < RowCount)
                Row = row;
        }

        internal void Step(int direction)
        {
            if (IsOpen && IsStep(direction))
                Row = Wrap(Row, direction, RowCount);
        }

        internal void Adjust(int direction)
        {
            if (!IsOpen || !IsStep(direction))
                return;

            switch (Row)
            {
                case 0:
                    draft.Volume = Math.Max(0, Math.Min(MaxVolume, draft.Volume + direction * VolumeStep));
                    break;
                case 1:
                    draft.Muted = !draft.Muted;
                    break;
                case 2:
                    draft.Fullscreen = !draft.Fullscreen;
                    break;
                case 3:
                    draft.Resolution = Wrap(draft.Resolution, direction, ResolutionWidths.Length);
                    break;
            }
        }

        internal bool Apply()
        {
            if (!IsOpen)
                return false;

            string value = Serialize(draft);
            try
            {
                SaveFailed = !save(value);
            }
            catch (Exception)
            {
                SaveFailed = true;
            }
            if (SaveFailed)
                return false;

            committed = draft;
            HasSaved = true;
            IsOpen = false;
            return true;
        }

        internal void DisplaySize(int desktopWidth, int desktopHeight, out int width, out int height)
        {
            width = Width;
            height = Height;
            if (Fullscreen)
                return;

            int scale = width / AspectWidth;
            if (desktopWidth <= 0 || desktopHeight <= 0)
                scale = Math.Min(scale, ResolutionWidths[0] / AspectWidth);
            if (desktopWidth > 0)
                scale = Math.Min(scale, (desktopWidth - WidthMargin) / AspectWidth);
            if (desktopHeight > 0)
                scale = Math.Min(scale, (desktopHeight - HeightMargin) / AspectHeight);

            // One aspect-ratio unit is the smallest positive 16:9 size.
            scale = Math.Max(1, scale);
            width = scale * AspectWidth;
            height = scale * AspectHeight;
        }

        private static bool IsStep(int direction) => direction == -1 || direction == 1;

        private static int Wrap(int index, int direction, int count) => (index + direction + count) % count;

        private static string ReadSaved(Func<string> read)
        {
            try
            {
                return read();
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string Serialize(Values values) => string.Join(":", FormatVersion,
            values.Volume.ToString(CultureInfo.InvariantCulture), values.Muted ? "1" : "0",
            values.Fullscreen ? "1" : "0", values.Resolution.ToString(CultureInfo.InvariantCulture));

        private static bool TryParse(string text, out Values values)
        {
            values = default;
            string[] fields = text?.Split(':');
            if (fields == null || fields.Length != 5 || fields[0] != FormatVersion
                || !int.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out int volume)
                || volume < 0 || volume > MaxVolume || volume % VolumeStep != 0
                || (fields[2] != "0" && fields[2] != "1") || (fields[3] != "0" && fields[3] != "1")
                || !int.TryParse(fields[4], NumberStyles.None, CultureInfo.InvariantCulture, out int resolution)
                || resolution < 0 || resolution >= ResolutionWidths.Length)
                return false;

            values = new Values
            {
                Volume = volume,
                Muted = fields[2] == "1",
                Fullscreen = fields[3] == "1",
                Resolution = resolution
            };
            return string.Equals(text, Serialize(values), StringComparison.Ordinal);
        }
    }
}
