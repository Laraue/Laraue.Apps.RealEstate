using Laraue.Apps.RealEstate.AppServices.TransportStops;
using Microsoft.AspNetCore.Mvc;

namespace Laraue.Apps.RealEstate.ApiHost.Controllers;

// ApiController makes the action part of the OpenAPI document the frontend's client is generated from
[ApiController]
[Route("api/metro-stations")]
public class MetroStationsController : ControllerBase
{
    private readonly IMetroStationsStorage _metroStationsStorage;

    public MetroStationsController(IMetroStationsStorage metroStationsStorage)
    {
        _metroStationsStorage = metroStationsStorage;
    }

    [HttpGet]
    public MetroStationData[] GetMetroStations()
    {
        return _metroStationsStorage.GetMetroStations();
    }
}