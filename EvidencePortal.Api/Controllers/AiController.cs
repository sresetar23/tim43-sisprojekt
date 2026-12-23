using EvidencePortal.Api.Dtos;
using EvidencePortal.Api.Services.Ai;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace EvidencePortal.Api.Controllers;

[ApiController]
[Route("api/ai")]
public class AiController(IOptionsMonitor<OpenAiOptions> options) : ControllerBase
{
    [HttpGet("status")]
    public AiStatusDto Status()
    {
        var o = options.CurrentValue;
        return new AiStatusDto(o.IsConfigured, o.IsConfigured ? o.Model : null);
    }
}
