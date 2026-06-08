using CovidOData.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OData.Query;
using Microsoft.AspNetCore.OData.Routing.Controllers;

namespace CovidOData.Api.Controllers;

public sealed class DailyReportsController : ODataController
{
    private readonly CovidDataService _dataService;

    public DailyReportsController(CovidDataService dataService)
    {
        _dataService = dataService;
    }

    [EnableQuery]
    public async Task<ActionResult<IQueryable<DailyReport>>> Get()
    {
        return Ok(await _dataService.GetDailyReportsAsync());
    }
}
