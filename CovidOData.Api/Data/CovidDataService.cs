using System.Globalization;

namespace CovidOData.Api.Data;

public sealed class CovidDataService
{
    private const string ConfirmedUrl = "https://raw.githubusercontent.com/CSSEGISandData/COVID-19/master/csse_covid_19_data/csse_covid_19_time_series/time_series_covid19_confirmed_global.csv";
    private const string DeathsUrl = "https://raw.githubusercontent.com/CSSEGISandData/COVID-19/master/csse_covid_19_data/csse_covid_19_time_series/time_series_covid19_deaths_global.csv";
    private const string RecoveredUrl = "https://raw.githubusercontent.com/CSSEGISandData/COVID-19/master/csse_covid_19_data/csse_covid_19_time_series/time_series_covid19_recovered_global.csv";
    private const string DailyReportsUrl = "https://raw.githubusercontent.com/CSSEGISandData/COVID-19/master/csse_covid_19_data/csse_covid_19_daily_reports_us/02-21-2022.csv";

    private readonly HttpClient _httpClient;
    private readonly Lazy<Task<CovidDataset>> _dataset;

    public CovidDataService(HttpClient httpClient)
    {
        _httpClient = httpClient;
        _dataset = new Lazy<Task<CovidDataset>>(LoadAsync);
    }

    public async Task<IQueryable<CountryCase>> GetCountriesAsync()
    {
        var dataset = await _dataset.Value;
        return dataset.Countries.AsQueryable();
    }

    public async Task<IQueryable<DailyReport>> GetDailyReportsAsync()
    {
        var dataset = await _dataset.Value;
        return dataset.DailyReports.AsQueryable();
    }

    private async Task<CovidDataset> LoadAsync()
    {
        try
        {
            var confirmedTask = DownloadCsvAsync(ConfirmedUrl);
            var deathsTask = DownloadCsvAsync(DeathsUrl);
            var recoveredTask = DownloadCsvAsync(RecoveredUrl);
            var dailyReportsTask = DownloadCsvAsync(DailyReportsUrl);

            await Task.WhenAll(confirmedTask, deathsTask, recoveredTask, dailyReportsTask);

            return new CovidDataset
            {
                Countries = BuildCountries(
                    confirmedTask.Result,
                    deathsTask.Result,
                    recoveredTask.Result),
                DailyReports = BuildDailyReports(dailyReportsTask.Result)
            };
        }
        catch
        {
            return SeedDataset();
        }
    }

    private async Task<IReadOnlyList<Dictionary<string, string>>> DownloadCsvAsync(string url)
    {
        var csv = await _httpClient.GetStringAsync(url);
        return ParseCsv(csv);
    }

    private static IReadOnlyList<CountryCase> BuildCountries(
        IReadOnlyList<Dictionary<string, string>> confirmedRows,
        IReadOnlyList<Dictionary<string, string>> deathRows,
        IReadOnlyList<Dictionary<string, string>> recoveredRows)
    {
        var confirmedLatest = FindDateColumns(confirmedRows).TakeLast(2).ToArray();
        var deathLatest = FindDateColumns(deathRows).TakeLast(1).Single();
        var recoveredLatest = FindDateColumns(recoveredRows).TakeLast(1).Single();

        var deathsByCountry = SumByCountry(deathRows, deathLatest);
        var recoveredByCountry = SumByCountry(recoveredRows, recoveredLatest);
        var latestDate = ParseDate(confirmedLatest[^1]);

        var rows = confirmedRows
            .GroupBy(row => Value(row, "Country/Region"))
            .Select((group, index) =>
            {
                var country = group.Key;
                var confirmed = group.Sum(row => IntValue(row, confirmedLatest[^1]));
                var previousConfirmed = group.Sum(row => IntValue(row, confirmedLatest[0]));
                var deaths = deathsByCountry.GetValueOrDefault(country);
                var recovered = recoveredByCountry.GetValueOrDefault(country);
                var provinceCount = group.Count();

                return new CountryCase
                {
                    Id = index + 1,
                    CountryRegion = country,
                    Latitude = group.Sum(row => DoubleValue(row, "Lat")) / provinceCount,
                    Longitude = group.Sum(row => DoubleValue(row, "Long")) / provinceCount,
                    Confirmed = confirmed,
                    Deaths = deaths,
                    Recovered = recovered,
                    Active = Math.Max(confirmed - deaths - recovered, 0),
                    DailyIncrease = Math.Max(confirmed - previousConfirmed, 0),
                    LastUpdate = latestDate
                };
            })
            .OrderByDescending(country => country.Confirmed)
            .ToList();

        for (var i = 0; i < rows.Count; i++)
        {
            rows[i].Id = i + 1;
        }

        return rows;
    }

    private static IReadOnlyList<DailyReport> BuildDailyReports(IReadOnlyList<Dictionary<string, string>> rows)
    {
        return rows
            .Select((row, index) => new DailyReport
            {
                Id = index + 1,
                ProvinceState = Value(row, "Province_State"),
                CountryRegion = Value(row, "Country_Region"),
                Iso3 = Value(row, "ISO3"),
                Latitude = DoubleValue(row, "Lat"),
                Longitude = DoubleValue(row, "Long_"),
                Confirmed = IntValue(row, "Confirmed"),
                Deaths = IntValue(row, "Deaths"),
                Recovered = IntValue(row, "Recovered"),
                Active = IntValue(row, "Active"),
                IncidentRate = DoubleValue(row, "Incident_Rate"),
                CaseFatalityRatio = DoubleValue(row, "Case_Fatality_Ratio"),
                LastUpdate = DateTimeOffset.TryParse(Value(row, "Last_Update"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var lastUpdate)
                    ? lastUpdate
                    : DateTimeOffset.MinValue
            })
            .OrderByDescending(report => report.Confirmed)
            .ToList();
    }

    private static Dictionary<string, int> SumByCountry(IReadOnlyList<Dictionary<string, string>> rows, string metricColumn)
    {
        return rows
            .GroupBy(row => Value(row, "Country/Region"))
            .ToDictionary(group => group.Key, group => group.Sum(row => IntValue(row, metricColumn)));
    }

    private static IReadOnlyList<string> FindDateColumns(IReadOnlyList<Dictionary<string, string>> rows)
    {
        return rows.First().Keys
            .Where(key => DateTimeOffset.TryParseExact(key, "M/d/yy", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _))
            .ToList();
    }

    private static IReadOnlyList<Dictionary<string, string>> ParseCsv(string csv)
    {
        var lines = csv.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
        var headers = SplitCsvLine(lines[0]);
        var output = new List<Dictionary<string, string>>();

        foreach (var line in lines.Skip(1))
        {
            var values = SplitCsvLine(line);
            var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < headers.Count; i++)
            {
                row[headers[i]] = i < values.Count ? values[i] : "";
            }

            output.Add(row);
        }

        return output;
    }

    private static IReadOnlyList<string> SplitCsvLine(string line)
    {
        var values = new List<string>();
        var current = new System.Text.StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (c == '"' && inQuotes && i + 1 < line.Length && line[i + 1] == '"')
            {
                current.Append('"');
                i++;
            }
            else if (c == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (c == ',' && !inQuotes)
            {
                values.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(c);
            }
        }

        values.Add(current.ToString());
        return values;
    }

    private static DateTimeOffset ParseDate(string value)
    {
        return DateTimeOffset.ParseExact(value, "M/d/yy", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);
    }

    private static string Value(Dictionary<string, string> row, string key)
    {
        return row.TryGetValue(key, out var value) ? value : "";
    }

    private static int IntValue(Dictionary<string, string> row, string key)
    {
        return double.TryParse(Value(row, key), NumberStyles.Any, CultureInfo.InvariantCulture, out var value)
            ? Convert.ToInt32(value)
            : 0;
    }

    private static double DoubleValue(Dictionary<string, string> row, string key)
    {
        return double.TryParse(Value(row, key), NumberStyles.Any, CultureInfo.InvariantCulture, out var value)
            ? value
            : 0;
    }

    private static CovidDataset SeedDataset()
    {
        var lastUpdate = new DateTimeOffset(2022, 2, 21, 0, 0, 0, TimeSpan.Zero);
        var countries = new List<CountryCase>
        {
            new() { Id = 1, CountryRegion = "US", Latitude = 40, Longitude = -100, Confirmed = 78491138, Deaths = 934051, Recovered = 0, Active = 77557087, DailyIncrease = 90000, LastUpdate = lastUpdate },
            new() { Id = 2, CountryRegion = "India", Latitude = 21, Longitude = 78, Confirmed = 42800000, Deaths = 512000, Recovered = 42000000, Active = 288000, DailyIncrease = 13000, LastUpdate = lastUpdate },
            new() { Id = 3, CountryRegion = "Brazil", Latitude = -14, Longitude = -52, Confirmed = 28100000, Deaths = 644000, Recovered = 26000000, Active = 1456000, DailyIncrease = 70000, LastUpdate = lastUpdate },
            new() { Id = 4, CountryRegion = "France", Latitude = 46, Longitude = 2, Confirmed = 22500000, Deaths = 137000, Recovered = 0, Active = 22363000, DailyIncrease = 65000, LastUpdate = lastUpdate },
            new() { Id = 5, CountryRegion = "United Kingdom", Latitude = 55, Longitude = -3, Confirmed = 18700000, Deaths = 161000, Recovered = 0, Active = 18539000, DailyIncrease = 45000, LastUpdate = lastUpdate }
        };

        return new CovidDataset
        {
            Countries = countries,
            DailyReports = [
                new DailyReport { Id = 1, ProvinceState = "California", CountryRegion = "US", Iso3 = "USA", Latitude = 36.1, Longitude = -119.7, Confirmed = 8440000, Deaths = 81900, Recovered = 0, Active = 8358100, IncidentRate = 21300, CaseFatalityRatio = 0.97, LastUpdate = lastUpdate },
                new DailyReport { Id = 2, ProvinceState = "Texas", CountryRegion = "US", Iso3 = "USA", Latitude = 31.1, Longitude = -97.6, Confirmed = 6410000, Deaths = 82700, Recovered = 0, Active = 6327300, IncidentRate = 22100, CaseFatalityRatio = 1.29, LastUpdate = lastUpdate }
            ]
        };
    }
}
