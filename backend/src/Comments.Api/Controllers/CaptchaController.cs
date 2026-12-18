using Comments.Api.Security;
using Microsoft.AspNetCore.RateLimiting;
using Comments.Application.Abstractions.Security;
using Comments.Application.Security.Captcha;
using Microsoft.AspNetCore.Mvc;

namespace Comments.Api.Controllers;

[ApiController]
[Route("api/captcha")]
public sealed class CaptchaController(
    ICaptchaService captchaService) : ControllerBase
{
    [HttpGet]
    [EnableRateLimiting(RateLimitingPolicies.Captcha)]
    [ResponseCache(
        NoStore = true,
        Location = ResponseCacheLocation.None)]
    [ProducesResponseType<CaptchaChallenge>(
        StatusCodes.Status200OK)]
    [ProducesResponseType(
        StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<CaptchaChallenge>> Generate(
        CancellationToken cancellationToken)
    {
        var challenge = await captchaService.GenerateAsync(
            cancellationToken);

        return Ok(challenge);
    }
}
