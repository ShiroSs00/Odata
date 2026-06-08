namespace CovidOData.Api.Data;

public sealed class CovidDataset
{
    public IReadOnlyList<CountryCase> Countries { get; init; } = [];

    public IReadOnlyList<DailyReport> DailyReports { get; init; } = [];
}
