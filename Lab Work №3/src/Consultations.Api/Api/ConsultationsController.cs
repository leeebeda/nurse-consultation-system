using System.Security.Claims;
using Consultations.Application;
using Consultations.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Consultations.Api;

[ApiController]
[Route("api/consultations")]
[Authorize(Roles = "Client")]
public sealed class ConsultationsController(ConsultationService consultations, IClientAccess access) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ConsultationReceipt>> CreateAsync(CreateConsultationCommand command, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var clientId))
            return Unauthorized();
        if (!await access.CanCreateAsync(clientId, ct))
            return Forbid();
        try
        {
            var result = await consultations.CreateAsync(command, clientId, ct);
            return StatusCode(result.IsNew ? 201 : 200, result.Receipt);
        }
        catch (IntakeValidationException ex)
        {
            return Problem(statusCode: 400, title: "Обращение не создано", detail: ex.Message);
        }
        catch (OperationConflictException ex)
        {
            return Problem(statusCode: 409, title: "Конфликт ID обращения", detail: ex.Message);
        }
    }
}
