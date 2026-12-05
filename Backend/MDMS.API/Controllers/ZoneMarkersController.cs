using MDMS.Application.Common.Interfaces;
using MDMS.Application.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MDMS.API.Controllers;

[Route("api/zones/markers")]
[Authorize(Roles = "EnterpriseAdmin,ZoneAdmin")]
public sealed class ZoneMarkersController(IZoneMarkerReadService zoneMarkers) : ApiControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ZoneMarkerDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMarkers(CancellationToken cancellationToken) =>
        Ok(await zoneMarkers.GetMarkersAsync(cancellationToken));
}
