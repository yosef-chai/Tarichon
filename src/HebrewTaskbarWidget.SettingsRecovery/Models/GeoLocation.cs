namespace HebrewTaskbarWidget.Models
{
    /// <summary>מיקום לחישוב הזמנים: רוחב, אורך, גובה (משפיע על הנץ והשקיעה) ואזור זמן.</summary>
    public sealed class GeoLocation
    {
        public required string Name { get; init; }
        public required double LatitudeDegrees { get; init; }
        public required double LongitudeDegrees { get; init; }
        public double ElevationMeters { get; init; }
        public required string TimeZoneId { get; init; }

        /// <summary>ירושלים.</summary>
        public static GeoLocation JerusalemDefault => new()
        {
            Name = "ירושלים",
            LatitudeDegrees = 31.7683,
            LongitudeDegrees = 35.2137,
            ElevationMeters = 754,
            TimeZoneId = "Israel Standard Time", // מזוהה גם ב-Windows וגם (fallback) כ-Asia/Jerusalem ב-.NET 8
        };
    }
}
