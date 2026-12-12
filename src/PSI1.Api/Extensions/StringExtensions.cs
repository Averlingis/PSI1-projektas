namespace PSI1.Api.Extensions;

public static class StringExtensions
{
    public static string ToLowerTrimmed(this string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        // Invariant lowercasing gives the same result whatever the server's language settings are,
        // so duplicate checks work the same on every machine.
        return value.Trim().ToLowerInvariant();
    }
}
