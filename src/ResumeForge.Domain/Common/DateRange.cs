namespace ResumeForge.Domain.Common;

/// <summary>
/// A month-precision period of time, such as a job or a degree.
/// <see cref="End"/> is <c>null</c> while the period is ongoing ("Present").
/// </summary>
public sealed record DateRange
{
    public DateOnly Start { get; }
    public DateOnly? End { get; }

    public DateRange(DateOnly start, DateOnly? end = null)
    {
        if (end is { } e && e < start)
        {
            throw new ArgumentException("End date cannot be before start date.", nameof(end));
        }

        // Resumes show months, not days: normalize to the first of the month.
        Start = new DateOnly(start.Year, start.Month, 1);
        End = end is { } en ? new DateOnly(en.Year, en.Month, 1) : null;
    }

    public bool IsCurrent => End is null;

    /// <summary>Formats the range the way resumes do, e.g. "Mar 2019 – Present".</summary>
    public override string ToString()
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        var end = End is { } e ? e.ToString("MMM yyyy", culture) : "Present";
        return $"{Start.ToString("MMM yyyy", culture)} – {end}";
    }
}
