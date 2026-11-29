using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SkiaSharp;

namespace DaymarkWallpaper;

public readonly record struct DayCell(int DayOfYear, SKRect Bounds, bool IsMonthStart);
public readonly record struct MonthCell(int Month, SKRect Bounds);

public sealed record WallpaperGeometry(
    SKRect DateCard,
    SKRect GridBounds,
    SKRect ProgressBounds,
    IReadOnlyList<DayCell> Days,
    IReadOnlyList<MonthCell> Months,
    int Columns);

public readonly record struct WallpaperPalette(
    SKColor Background,
    SKColor BackgroundHighlight,
    SKColor Accent,
    SKColor Text,
    SKColor MutedText);

public static class WallpaperLogic
{
    private const float GreenHueStart = 55f;
    private const float GreenHueEnd = 210f;

    public static int DaysInYear(int year) => DateTime.IsLeapYear(year) ? 366 : 365;

    public static int DayOfYear(DateOnly date) => date.DayOfYear;

    // Include today, matching the filled day blocks and the day-count caption.
    public static float YearProgress(DateOnly date) => date.DayOfYear / (float)DaysInYear(date.Year);

    public static (int Width, int Height) RenderingResolutionForScreen(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        var aspectRatio = width / (double)height;
        var isWidescreen = Math.Abs(aspectRatio - 16d / 9d) <= Math.Abs(aspectRatio - 16d / 10d);
        return (isWidescreen ? 3840 : 3456, 2160);
    }

    public static WallpaperPalette PaletteFor(DateOnly date)
    {
        var seed = SHA256.HashData(Encoding.UTF8.GetBytes(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
        var hue = WithoutGreenHue(seed[0] * (360f / 256f));
        var background = FromHsv(hue, 0.22f + seed[1] / 255f * 0.12f, 0.12f + seed[2] / 255f * 0.055f);
        var highlight = FromHsv(hue, 0.20f + seed[1] / 255f * 0.10f, 0.15f + seed[2] / 255f * 0.055f);
        var accentHue = WithoutGreenHue((hue + 158f + seed[3] / 255f * 34f) % 360f);
        var accent = FromHsv(accentHue, 0.28f + seed[4] / 255f * 0.14f, 0.80f + seed[5] / 255f * 0.10f);

        return new WallpaperPalette(
            background,
            highlight,
            accent,
            new SKColor(239, 239, 232),
            new SKColor(191, 195, 190));
    }

    public static WallpaperGeometry CreateGeometry(DateOnly date, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        var screenWidth = (float)width;
        var screenHeight = (float)height;
        var cardHeight = screenHeight * 0.22f;
        var cardWidth = Math.Min(screenWidth * 0.24f, Math.Min(screenHeight, screenWidth) * 0.30f);
        var gridWidth = screenWidth * 0.64f;
        var gridHeight = screenHeight * 0.31f;
        var progressHeight = screenHeight * 0.045f;
        var upperGap = screenHeight * 0.065f;
        var lowerGap = screenHeight * 0.045f;
        var compositionHeight = cardHeight + upperGap + gridHeight + lowerGap + progressHeight;
        var compositionTop = (screenHeight - compositionHeight) / 2f;
        var centerX = screenWidth / 2f;

        var cardTop = compositionTop;
        var dateCard = new SKRect(
            centerX - cardWidth / 2f,
            cardTop,
            centerX + cardWidth / 2f,
            cardTop + cardHeight);
        var gridTop = dateCard.Bottom + upperGap;
        var gridBounds = new SKRect(centerX - gridWidth / 2f, gridTop, centerX + gridWidth / 2f, gridTop + gridHeight);
        var progressTop = gridBounds.Bottom + lowerGap;
        var progressBounds = new SKRect(
            centerX - gridWidth / 2f,
            progressTop,
            centerX + gridWidth / 2f,
            progressTop + progressHeight);

        var totalDays = DaysInYear(date.Year);
        const int monthsAcross = 6;
        const int monthRows = 2;
        const int weekdays = 7;
        const int weeks = 6;
        const double gapRatio = 0.42;
        const double monthGapRatio = 0.72;
        var monthWidthRatio = weekdays + (weekdays - 1) * gapRatio;
        var monthHeightRatio = weeks + (weeks - 1) * gapRatio;
        var availableWidth = (double)gridBounds.Right - gridBounds.Left;
        var availableHeight = (double)gridBounds.Bottom - gridBounds.Top;
        var cellSize = Math.Min(
            availableWidth / (monthsAcross * monthWidthRatio + (monthsAcross - 1) * monthGapRatio),
            availableHeight / (monthRows * monthHeightRatio + (monthRows - 1) * monthGapRatio));
        var gap = cellSize * gapRatio;
        var monthGap = cellSize * monthGapRatio;
        var monthWidth = cellSize * monthWidthRatio;
        var monthHeight = cellSize * monthHeightRatio;
        var left = gridBounds.Left + (availableWidth - monthsAcross * monthWidth - (monthsAcross - 1) * monthGap) / 2;
        var top = gridBounds.Top + (availableHeight - monthRows * monthHeight - (monthRows - 1) * monthGap) / 2;
        var days = new List<DayCell>(totalDays);
        var months = new List<MonthCell>(12);

        for (var month = 1; month <= 12; month++)
        {
            var monthLeft = left + (month - 1) % monthsAcross * (monthWidth + monthGap);
            var monthTop = top + (month - 1) / monthsAcross * (monthHeight + monthGap);
            months.Add(new MonthCell(month,
                new SKRect((float)monthLeft, (float)monthTop, (float)(monthLeft + monthWidth), (float)(monthTop + monthHeight))));
            var first = new DateOnly(date.Year, month, 1);
            // Monday-first columns; reserve six week rows for every month.
            var offset = ((int)first.DayOfWeek + 6) % weekdays;
            for (var day = 1; day <= DateTime.DaysInMonth(date.Year, month); day++)
            {
                var slot = offset + day - 1;
                var x = monthLeft + slot % weekdays * (cellSize + gap);
                var y = monthTop + slot / weekdays * (cellSize + gap);
                days.Add(new DayCell(
                    first.DayOfYear + day - 1,
                    new SKRect((float)x, (float)y, (float)(x + cellSize), (float)(y + cellSize)),
                    day == 1 && month > 1));
            }
        }

        return new WallpaperGeometry(dateCard, gridBounds, progressBounds, days, months, monthsAcross * weekdays);
    }

    private static float WithoutGreenHue(float hue)
    {
        var availableRange = 360f - (GreenHueEnd - GreenHueStart);
        var mappedHue = hue % 360f * (availableRange / 360f);
        return mappedHue < GreenHueStart
            ? mappedHue
            : mappedHue + GreenHueEnd - GreenHueStart;
    }

    private static SKColor FromHsv(float hue, float saturation, float value)
    {
        var chroma = value * saturation;
        var secondary = chroma * (1f - Math.Abs(hue / 60f % 2f - 1f));
        var offset = value - chroma;
        var (red, green, blue) = hue switch
        {
            < 60f => (chroma, secondary, 0f),
            < 120f => (secondary, chroma, 0f),
            < 180f => (0f, chroma, secondary),
            < 240f => (0f, secondary, chroma),
            < 300f => (secondary, 0f, chroma),
            _ => (chroma, 0f, secondary)
        };

        return new SKColor(
            (byte)Math.Round((red + offset) * 255f),
            (byte)Math.Round((green + offset) * 255f),
            (byte)Math.Round((blue + offset) * 255f));
    }
}