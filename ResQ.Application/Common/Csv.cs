namespace ResQ.Application.Common;

public static class Csv
{
    // One safe CSV cell. Text that starts with = + - @ could run as a formula in Excel, so it gets a quote in front.
    public static string Cell(object? value)
    {
        var s = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "";
        if (value is string && s.Length > 0 && "=+-@\t\r".Contains(s[0])) s = "'" + s;
        return "\"" + s.Replace("\"", "\"\"") + "\"";
    }

    public static string Row(params object?[] cells) => string.Join(",", cells.Select(Cell));
}
