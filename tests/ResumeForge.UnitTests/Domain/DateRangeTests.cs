using ResumeForge.Domain.Common;

namespace ResumeForge.UnitTests.Domain;

public class DateRangeTests
{
    [Fact]
    public void Constructor_EndBeforeStart_Throws()
    {
        var start = new DateOnly(2020, 5, 1);
        var end = new DateOnly(2019, 1, 1);

        Assert.Throws<ArgumentException>(() => new DateRange(start, end));
    }

    [Fact]
    public void Constructor_NormalizesToFirstOfMonth()
    {
        var range = new DateRange(new DateOnly(2019, 3, 17), new DateOnly(2021, 8, 30));

        Assert.Equal(new DateOnly(2019, 3, 1), range.Start);
        Assert.Equal(new DateOnly(2021, 8, 1), range.End);
    }

    [Fact]
    public void NoEndDate_IsCurrent_AndShowsPresent()
    {
        var range = new DateRange(new DateOnly(2019, 3, 1));

        Assert.True(range.IsCurrent);
        Assert.EndsWith("Present", range.ToString(), StringComparison.Ordinal);
    }
}
