using System.ComponentModel.DataAnnotations;

namespace CovidOData.Api.Data;

public sealed class DailyReport
{
    [Key]
    public int Id { get; set; }

    public string ProvinceState { get; set; } = "";

    public string CountryRegion { get; set; } = "";

    public string Iso3 { get; set; } = "";

    public double Latitude { get; set; }

    public double Longitude { get; set; }

    public int Confirmed { get; set; }

    public int Deaths { get; set; }

    public int Recovered { get; set; }

    public int Active { get; set; }

    public double IncidentRate { get; set; }

    public double CaseFatalityRatio { get; set; }

    public DateTimeOffset LastUpdate { get; set; }
}
