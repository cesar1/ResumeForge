namespace ResumeForge.Domain.Common;

/// <summary>Input checks shared by the domain types. Each returns the cleaned (trimmed) value.</summary>
public static class Guard
{
    public static string Required(string? value, string field, int maxLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new DomainValidationException($"{field} is required.");
        }

        return MaxLength(trimmed, field, maxLength);
    }

    public static string? Optional(string? value, string field, int maxLength)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : MaxLength(trimmed, field, maxLength);
    }

    /// <summary>Optional absolute http(s) URL. Rejects javascript:, data:, relative paths, etc.</summary>
    public static string? OptionalUrl(string? value, string field, int maxLength)
    {
        var trimmed = Optional(value, field, maxLength);
        if (trimmed is null)
        {
            return null;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            throw new DomainValidationException($"{field} must be a full web address starting with https://.");
        }

        return trimmed;
    }

    /// <summary>Both dates optional; when both are given the end can't be before the start.</summary>
    public static void DateOrder(DateOnly? start, DateOnly? end, string field)
    {
        if (start is { } s && end is { } e && e < s)
        {
            throw new DomainValidationException($"{field}: end date cannot be before start date.");
        }
    }

    private static string MaxLength(string value, string field, int maxLength) =>
        value.Length <= maxLength
            ? value
            : throw new DomainValidationException($"{field} must be {maxLength} characters or fewer.");
}
