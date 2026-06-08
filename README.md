# COVID-19 OData Dashboard

This project implements an ASP.NET Core OData API and a static frontend dashboard for the Johns Hopkins CSSE COVID-19 CSV data flow.

## Data Flow

- Confirmed time series: `time_series_covid19_confirmed_global.csv`
- Deaths time series: `time_series_covid19_deaths_global.csv`
- Recovered time series: `time_series_covid19_recovered_global.csv`
- Daily US report: `02-21-2022.csv`

The API downloads these CSV files, parses them in memory, aggregates global time-series rows by country, and exposes the result through OData.

## Database Design

If persisted to a relational database, the schema should be:

```mermaid
erDiagram
    COUNTRY {
        int CountryId PK
        string CountryRegion
        decimal Latitude
        decimal Longitude
    }

    COUNTRY_DAILY_FACT {
        int CountryDailyFactId PK
        int CountryId FK
        date ReportDate
        int Confirmed
        int Deaths
        int Recovered
        int Active
        int DailyIncrease
    }

    US_DAILY_REPORT {
        int DailyReportId PK
        string ProvinceState
        string CountryRegion
        string Iso3
        decimal Latitude
        decimal Longitude
        int Confirmed
        int Deaths
        int Recovered
        int Active
        decimal IncidentRate
        decimal CaseFatalityRatio
        datetime LastUpdate
    }

    COUNTRY ||--o{ COUNTRY_DAILY_FACT : has
```

The current implementation uses the same logical model in memory:

- `CountryCase`: latest country-level aggregate used by the map, treemap, stats, and table.
- `DailyReport`: US province/state daily report rows.

## OData Endpoints

- `GET /odata/$metadata`
- `GET /odata/Countries`
- `GET /odata/DailyReports`

Examples:

```http
GET /odata/Countries?$orderby=Confirmed desc&$top=10
GET /odata/Countries?$filter=Deaths gt 100000&$select=CountryRegion,Deaths
GET /odata/DailyReports?$filter=ProvinceState eq 'California'
```

## Run

```powershell
cd CovidOData.Api
dotnet run
```

Open the printed local URL in a browser. The dashboard is served from `/`.
