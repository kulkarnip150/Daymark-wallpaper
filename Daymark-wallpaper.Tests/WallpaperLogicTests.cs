using DaymarkWallpaper;
using SkiaSharp;
using Xunit;

namespace DaymarkWallpaper.Tests;

public sealed class WallpaperLogicTests
{
    [Theory]
    [InlineData(1280, 720, 3840, 2160)]
    [InlineData(1366, 768, 3840, 2160)]
    [InlineData(1920, 1080, 3840, 2160)]
    [InlineData(2560, 1440, 3840, 2160)]
    [InlineData(3840, 2160, 3840, 2160)]
    [InlineData(1280, 800, 3456, 2160)]
    [InlineData(1920, 1200, 3456, 2160)]
    [InlineData(2560, 1600, 3456, 2160)]
    [InlineData(3456, 2160, 3456, 2160)]
    public void RenderingResolutionUsesFixedAspectMatchedImagesWithin4K(
        int screenWidth, int screenHeight, int expectedWidth, int expectedHeight)
    {
        var resolution = WallpaperLogic.RenderingResolutionForScreen(screenWidth, screenHeight);

        Assert.Equal((expectedWidth, expectedHeight), resolution);
        Assert.True(resolution.Width <= 3840);
        Assert.True(resolution.Height <= 2160);
        Assert.InRange(Math.Abs(resolution.Width / (double)resolution.Height - screenWidth / (double)screenHeight),
            0, 0.005);
    }

    [Theory]
    [InlineData(0, 1080)]
    [InlineData(1920, 0)]
    [InlineData(-1, 1080)]
    [InlineData(1920, -1)]
    public void RenderingResolutionRejectsInvalidScreenDimensions(int width, int height) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => WallpaperLogic.RenderingResolutionForScreen(width, height));

    [Theory]
    [InlineData(2026, 365)]
    [InlineData(2028, 366)]
    [InlineData(1900, 365)]
    [InlineData(2000, 366)]
    [InlineData(2100, 365)]
    public void DaysInYearUsesCalendarYear(int year, int expected) =>
        Assert.Equal(expected, WallpaperLogic.DaysInYear(year));

    [Theory]
    [InlineData("2026-01-01", 1, 365)]
    [InlineData("2026-06-30", 181, 365)]
    [InlineData("2026-12-31", 365, 365)]
    [InlineData("2028-02-29", 60, 366)]
    [InlineData("2028-12-31", 366, 366)]
    public void DayNumberAndYearLengthAreCorrect(string input, int expectedDay, int expectedDays)
    {
        var date = DateOnly.Parse(input);
        Assert.Equal(expectedDay, WallpaperLogic.DayOfYear(date));
        Assert.Equal(expectedDays, WallpaperLogic.DaysInYear(date.Year));
    }

    [Theory]
    [InlineData("2026-01-31", 31)]
    [InlineData("2026-02-01", 32)]
    [InlineData("2026-02-28", 59)]
    [InlineData("2028-02-29", 60)]
    [InlineData("2026-03-01", 60)]
    [InlineData("2026-04-01", 91)]
    [InlineData("2026-06-01", 152)]
    [InlineData("2026-12-01", 335)]
    [InlineData("2026-12-31", 365)]
    public void MonthBoundaryDatesHaveCorrectDayNumbers(string input, int expectedDay) =>
        Assert.Equal(expectedDay, WallpaperLogic.DayOfYear(DateOnly.Parse(input)));

    [Theory]
    [InlineData(2026, new[] { 32, 60, 91, 121, 152, 182, 213, 244, 274, 305, 335 })]
    [InlineData(2028, new[] { 32, 61, 92, 122, 153, 183, 214, 245, 275, 306, 336 })]
    public void MonthStartsAreMarkedAtActualCalendarBoundaries(int year, int[] expectedDayNumbers)
    {
        var layout = WallpaperLogic.CreateGeometry(new DateOnly(year, 1, 1), 1920, 1080);
        var actual = layout.Days.Where(day => day.IsMonthStart).Select(day => day.DayOfYear).ToArray();
        Assert.Equal(expectedDayNumbers, actual);
    }

    [Fact]
    public void PaletteIsRepeatableForADateAndChangesForAnotherDate()
    {
        var first = WallpaperLogic.PaletteFor(new DateOnly(2026, 10, 1));
        var repeated = WallpaperLogic.PaletteFor(new DateOnly(2026, 10, 1));
        var nextDay = WallpaperLogic.PaletteFor(new DateOnly(2026, 10, 2));

        Assert.Equal(first, repeated);
        Assert.NotEqual(first.Background, nextDay.Background);
        Assert.NotEqual(first.Accent, nextDay.Accent);
        Assert.True(first.Background.Red + first.Background.Green + first.Background.Blue < 210);
    }

    [Fact]
    public void BackgroundAndAccentPalettesAvoidGreenHues()
    {
        var firstDate = new DateOnly(2020, 1, 1);
        for (var day = 0; day < 3660; day++)
        {
            var date = firstDate.AddDays(day);
            var palette = WallpaperLogic.PaletteFor(date);
            AssertHueIsNotGreen(palette.Background, date, "background");
            AssertHueIsNotGreen(palette.BackgroundHighlight, date, "background highlight");
            AssertHueIsNotGreen(palette.Accent, date, "accent");
        }
    }

    private static void AssertHueIsNotGreen(SKColor color, DateOnly date, string paletteName)
    {
        var red = color.Red / 255d;
        var green = color.Green / 255d;
        var blue = color.Blue / 255d;
        var maximum = Math.Max(red, Math.Max(green, blue));
        var minimum = Math.Min(red, Math.Min(green, blue));
        var delta = maximum - minimum;
        var hue = maximum switch
        {
            var value when value == red => 60d * ((green - blue) / delta % 6),
            var value when value == green => 60d * ((blue - red) / delta + 2),
            _ => 60d * ((red - green) / delta + 4)
        };
        hue = (hue + 360d) % 360d;

        Assert.True(hue <= 65d || hue >= 200d,
            $"{date:yyyy-MM-dd} generated a green {paletteName} hue of {hue:F1} degrees.");
    }

    [Theory]
    [InlineData(2026, 3840, 2160)]
    [InlineData(2028, 3840, 2160)]
    [InlineData(2026, 3456, 2160)]
    [InlineData(2028, 3456, 2160)]
    public void CalendarAlignsEveryDayAndSeparatesMonthsWithoutOverlappingCells(int year, int width, int height)
    {
        var layout = WallpaperLogic.CreateGeometry(new DateOnly(year, 1, 1), width, height);
        var cellSize = layout.Days[0].Bounds.Width;
        var step = cellSize * 1.42f;
        Assert.Equal(12, layout.Months.Count);
        Assert.Equal(Enumerable.Range(1, WallpaperLogic.DaysInYear(year)), layout.Days.Select(day => day.DayOfYear));
        foreach (var month in layout.Months)
        {
            var first = new DateOnly(year, month.Month, 1);
            var count = DateTime.DaysInMonth(year, month.Month);
            var cells = layout.Days.Skip(first.DayOfYear - 1).Take(count).ToArray();
            Assert.True(layout.GridBounds.Contains(month.Bounds));
            for (var index = 0; index < count; index++)
            {
                var currentDate = new DateOnly(year, month.Month, index + 1);
                var column = ((int)currentDate.DayOfWeek + 6) % 7;
                var row = (((int)first.DayOfWeek + 6) % 7 + index) / 7;
                var cell = cells[index].Bounds;
                Assert.InRange(Math.Abs(cell.Width - cellSize), 0, 0.001f);
                Assert.InRange(Math.Abs(cell.Height - cellSize), 0, 0.001f);
                Assert.InRange(Math.Abs(cell.Left - month.Bounds.Left - column * step), 0, 0.001f);
                Assert.InRange(Math.Abs(cell.Top - month.Bounds.Top - row * step), 0, 0.001f);
                Assert.True(month.Bounds.Contains(cell));
            }
            if (month.Month % 6 != 0)
            {
                var next = layout.Months[month.Month];
                Assert.InRange((next.Bounds.Left - month.Bounds.Right) / cellSize, 0.719f, 0.721f);
                Assert.Equal(month.Bounds.Top, next.Bounds.Top);
            }
        }
        for (var index = 0; index < 6; index++)
        {
            Assert.Equal(layout.Months[index].Bounds.Left, layout.Months[index + 6].Bounds.Left);
            var gap = layout.Months[index + 6].Bounds.Top - layout.Months[index].Bounds.Bottom;
            Assert.InRange(gap / cellSize, 0.719f, 0.721f);
        }
    }

    [Theory]
    [InlineData(1900)]
    [InlineData(2000)]
    [InlineData(2023)]
    [InlineData(2024)]
    [InlineData(2025)]
    [InlineData(2026)]
    [InlineData(2027)]
    [InlineData(2028)]
    [InlineData(2029)]
    [InlineData(2030)]
    [InlineData(2100)]
    [InlineData(1)]
    [InlineData(9999)]
    public void CalendarGeometryIsIndependentOfTodayAndHandlesAllYearStarts(int year)
    {
        CalendarAlignsEveryDayAndSeparatesMonthsWithoutOverlappingCells(year, 3840, 2160);
        var first = WallpaperLogic.CreateGeometry(new DateOnly(year, 1, 1), 3840, 2160);
        var last = WallpaperLogic.CreateGeometry(new DateOnly(year, 12, 31), 3840, 2160);
        Assert.Equal(first.Days, last.Days);
        Assert.Equal(first.Months, last.Months);
    }

    [Theory]
    [InlineData("2026-01-01", 1, 365)]
    [InlineData("2026-07-02", 183, 365)]
    [InlineData("2028-02-29", 60, 366)]
    [InlineData("2028-07-01", 183, 366)]
    [InlineData("2026-12-31", 365, 365)]
    [InlineData("2028-12-31", 366, 366)]
    public void AccentBorderLengthMatchesInclusiveYearProgress(string input, int numerator, int denominator)
    {
        var date = DateOnly.Parse(input);
        var geometry = WallpaperLogic.CreateGeometry(date, 1920, 1080);
        using var outline = WallpaperRenderer.CreateDateCardOutline(geometry.DateCard, 1080 * 0.008f);
        using var measure = new SKPathMeasure(outline, false);
        using var segment = new SKPath();
        var expected = numerator / (float)denominator;
        Assert.Equal(expected, WallpaperLogic.YearProgress(date));
        Assert.True(measure.GetSegment(0, measure.Length * WallpaperLogic.YearProgress(date), segment, true));
        using var segmentMeasure = new SKPathMeasure(segment, false);
        Assert.InRange(Math.Abs(segmentMeasure.Length / measure.Length - expected), 0, 0.0001f);
        Assert.Equal(new SKPoint(geometry.DateCard.MidX, geometry.DateCard.Top), measure.GetPosition(0));
        Assert.True(measure.GetPosition(measure.Length * 0.1f).X > geometry.DateCard.MidX);
    }

    [Fact]
    public void RenderedHalfYearBorderAccentsRightSideButNotLeftSide()
    {
        var path = Path.Combine(Path.GetTempPath(), $"daymark-border-{Guid.NewGuid():N}.png");
        var date = new DateOnly(2028, 7, 1);
        try
        {
            WallpaperRenderer.Render(date, 3840, 2160, path);
            using var bitmap = SKBitmap.Decode(path);
            var bounds = WallpaperLogic.CreateGeometry(date, 3840, 2160).DateCard;
            var y = (int)bounds.MidY;
            static int Brightness(SKColor color) => color.Red + color.Green + color.Blue;
            int BorderContrast(float edge, int inwardDirection)
            {
                var x = (int)Math.Round(edge);
                var background = Brightness(bitmap.GetPixel(x + inwardDirection * 6, y));
                return Enumerable.Range(x - 1, 3).Max(sample => Brightness(bitmap.GetPixel(sample, y))) - background;
            }

            Assert.True(BorderContrast(bounds.Right, -1) > BorderContrast(bounds.Left, 1) + 25,
                "At half-year the clockwise border must accent the right edge, leaving the left edge muted.");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(2560, 1440)]
    [InlineData(3840, 2160)]
    [InlineData(3456, 2160)]
    [InlineData(3440, 1440)]
    [InlineData(5120, 1440)]
    public void LayoutFitsRequestedResolution(int width, int height)
    {
        var date = new DateOnly(2028, 12, 31);
        var layout = WallpaperLogic.CreateGeometry(date, width, height);
        var screen = new SKRect(0, 0, width, height);

        Assert.Equal(366, layout.Days.Count);
        Assert.All(layout.Days, day => Assert.True(screen.Contains(day.Bounds)));
        Assert.True(screen.Contains(layout.DateCard));
        Assert.True(screen.Contains(layout.GridBounds));
        Assert.True(screen.Contains(layout.ProgressBounds));
        Assert.All(layout.Months, month => Assert.True(layout.GridBounds.Contains(month.Bounds)));
    }

    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(3840, 2160)]
    [InlineData(3456, 2160)]
    public void RenderingIsByteDeterministicForTheSameDateAndResolution(int width, int height)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"daymark-wallpaper-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var firstPath = Path.Combine(directory, "first.png");
        var secondPath = Path.Combine(directory, "second.png");
        var otherDatePath = Path.Combine(directory, "other.png");

        try
        {
            WallpaperRenderer.Render(new DateOnly(2026, 10, 1), width, height, firstPath);
            WallpaperRenderer.Render(new DateOnly(2026, 10, 1), width, height, secondPath);
            WallpaperRenderer.Render(new DateOnly(2026, 10, 2), width, height, otherDatePath);

            Assert.Equal(File.ReadAllBytes(firstPath), File.ReadAllBytes(secondPath));
            Assert.NotEqual(File.ReadAllBytes(firstPath), File.ReadAllBytes(otherDatePath));
            using var bitmap = SKBitmap.Decode(firstPath);
            Assert.NotNull(bitmap);
            Assert.Equal(width, bitmap.Width);
            Assert.Equal(height, bitmap.Height);
            var layout = WallpaperLogic.CreateGeometry(new DateOnly(2026, 10, 1), width, height);
            var today = layout.Days[273].Bounds;
            var past = layout.Days[0].Bounds;
            var future = layout.Days[^1].Bounds;
            var todayColor = bitmap.GetPixel((int)today.MidX, (int)today.MidY);
            var pastColor = bitmap.GetPixel((int)past.MidX, (int)past.MidY);
            var futureColor = bitmap.GetPixel((int)future.MidX, (int)future.MidY);
            Assert.Equal(WallpaperLogic.PaletteFor(new DateOnly(2026, 10, 1)).Accent, todayColor);
            Assert.True(todayColor.Red + todayColor.Green + todayColor.Blue >
                pastColor.Red + pastColor.Green + pastColor.Blue);
            Assert.True(pastColor.Red + pastColor.Green + pastColor.Blue >
                futureColor.Red + futureColor.Green + futureColor.Blue);
            var glowX = (int)(today.Left - today.Width * 0.18f);
            var glowY = (int)today.MidY;
            var glowColor = bitmap.GetPixel(glowX, glowY);
            var backgroundLeft = bitmap.GetPixel(0, glowY);
            var backgroundRight = bitmap.GetPixel(width - 1, glowY);
            var position = glowX / (double)(width - 1);
            var backgroundBrightness =
                (backgroundLeft.Red + backgroundLeft.Green + backgroundLeft.Blue) * (1 - position) +
                (backgroundRight.Red + backgroundRight.Green + backgroundRight.Blue) * position;
            Assert.True(glowColor.Red + glowColor.Green + glowColor.Blue > backgroundBrightness + 6,
                "Today's soft glow must extend beyond the filled block.");
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
}