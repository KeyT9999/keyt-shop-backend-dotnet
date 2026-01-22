namespace KeytShop.Backend.WebApi.Utils;

public static class DateUtil
{
    /// <summary>
    /// Normalize date string to dd/MM/yyyy format
    /// Accepts formats like: 19/4/2025, 19/04/2025, 19-4-2025, 19.4.2025
    /// </summary>
    public static string NormalizeDate(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;
        // Replace - and . with /
        return input.Replace("-", "/").Replace(".", "/").Trim();
    }

    /// <summary>
    /// Parse date from flexible format (dd/MM/yyyy, dd/M/yyyy, etc.)
    /// </summary>
    public static DateTime ParseFlexibleDate(string dateStr)
    {
        string normalized = NormalizeDate(dateStr);
        string[] parts = normalized.Split('/');

        if (parts.Length != 3)
        {
            throw new ArgumentException($"Invalid date format: {dateStr}. Expected dd/MM/yyyy");
        }

        if (!int.TryParse(parts[0], out int day) ||
            !int.TryParse(parts[1], out int month) ||
            !int.TryParse(parts[2], out int year))
        {
            throw new ArgumentException($"Invalid date values: {dateStr}");
        }

        // Month is 1-indexed in DateTime constructor
        DateTime date = new DateTime(year, month, day);

        // Validate date
        if (date.Day != day || date.Month != month || date.Year != year)
        {
            throw new ArgumentException($"Invalid date: {dateStr}");
        }

        return date;
    }

    /// <summary>
    /// Format date to dd/MM/yyyy
    /// </summary>
    public static string FormatDate(DateTime date)
    {
        return date.ToString("dd/MM/yyyy");
    }
}
