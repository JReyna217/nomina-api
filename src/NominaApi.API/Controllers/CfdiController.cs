using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NominaApi.API.Extensions;
using NominaApi.Application.Abstractions;
using NominaApi.Application.DTOs.Cfdi;
using NominaApi.Application.Exceptions;

namespace NominaApi.API.Controllers;

[ApiController]
[Authorize]
[Route("api/cfdi")]
[Produces("application/json")]
public class CfdiController(ICfdiBatchProcessorService batchProcessor, ICfdiService cfdiService) : ControllerBase
{
    /// <summary>Carga por lote (multipart/form-data, campo "files") de 1 a N archivos XML de nómina.</summary>
    [HttpPost("upload")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<CfdiBatchResult>(StatusCodes.Status200OK)]
    public async Task<ActionResult<CfdiBatchResult>> Upload(
        [FromForm] List<IFormFile> files, CancellationToken ct)
    {
        if (files is null || files.Count == 0)
            throw new BadRequestException("Debes enviar al menos un archivo XML en el campo \"files\".");

        var inputs = files
            .Select(f => new CfdiFileInput(f.FileName, f.Length, f.OpenReadStream))
            .ToList();

        return Ok(await batchProcessor.ProcessAsync(User.GetUserId(), inputs, ct));
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<CfdiListItem>>> List(
        [FromQuery] int? year, [FromQuery] string? rfc,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        Ok(await cfdiService.ListAsync(User.GetUserId(), year, rfc, page, pageSize, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CfdiDetail>> Get(Guid id, CancellationToken ct) =>
        Ok(await cfdiService.GetAsync(User.GetUserId(), id, ct));
}
