namespace RoTools.Services;

/// <summary>
/// Just enough SemVer 2.0.0 to order "2.0.0-beta.1" before "2.0.0" and
/// "2.0.0-beta.2" after "2.0.0-beta.1".
/// </summary>
public static class SemVersion
{
    public static int Compare(string left, string right)
    {
        var (leftCore, leftPre) = Split(left);
        var (rightCore, rightPre) = Split(right);

        for (var i = 0; i < 3; i++)
        {
            var result = leftCore[i].CompareTo(rightCore[i]);
            if (result != 0) return result;
        }

        // A release outranks any pre-release of the same core version.
        if (leftPre.Length == 0 && rightPre.Length == 0) return 0;
        if (leftPre.Length == 0) return 1;
        if (rightPre.Length == 0) return -1;

        var leftParts = leftPre.Split('.');
        var rightParts = rightPre.Split('.');
        for (var i = 0; i < Math.Max(leftParts.Length, rightParts.Length); i++)
        {
            if (i >= leftParts.Length) return -1;
            if (i >= rightParts.Length) return 1;

            var leftNumeric = int.TryParse(leftParts[i], out var leftValue);
            var rightNumeric = int.TryParse(rightParts[i], out var rightValue);

            int result;
            if (leftNumeric && rightNumeric) result = leftValue.CompareTo(rightValue);
            else if (leftNumeric) result = -1;              // numeric sorts first
            else if (rightNumeric) result = 1;
            else result = string.CompareOrdinal(leftParts[i], rightParts[i]);

            if (result != 0) return result;
        }

        return 0;
    }

    private static (int[] Core, string PreRelease) Split(string version)
    {
        var value = version.Trim().TrimStart('v', 'V');

        var build = value.IndexOf('+');
        if (build >= 0) value = value[..build];

        var pre = string.Empty;
        var dash = value.IndexOf('-');
        if (dash >= 0)
        {
            pre = value[(dash + 1)..];
            value = value[..dash];
        }

        var core = new int[3];
        var parts = value.Split('.');
        for (var i = 0; i < 3 && i < parts.Length; i++)
            int.TryParse(parts[i], out core[i]);

        return (core, pre);
    }
}
