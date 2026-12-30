using ChaosParty.Api.Security;
using ChaosParty.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace ChaosParty.Api.Controllers;

public abstract class AuthenticatedControllerBase : ControllerBase
{
    protected bool TryResolvePlayerId(Guid? claimedPlayerId, out Guid playerId, out ActionResult? errorResult)
    {
        var authId = HttpContext.GetAuthenticatedPlayerId();
        if (!authId.HasValue)
        {
            playerId = Guid.Empty;
            errorResult = Unauthorized(new { error = "نشست احراز هویت معتبر نیست. لطفاً صفحه را رفرش کنید." });
            return false;
        }

        if (claimedPlayerId.HasValue && claimedPlayerId.Value != Guid.Empty && claimedPlayerId.Value != authId.Value)
        {
            playerId = Guid.Empty;
            errorResult = StatusCode(StatusCodes.Status403Forbidden, new { error = "هویت بازیکن با توکن نشست هم‌خوانی ندارد." });
            return false;
        }

        playerId = authId.Value;
        errorResult = null;
        return true;
    }

    protected async Task<ActionResult<T>> ExecuteSafeAsync<T>(Func<Task<T>> action)
    {
        try { return Ok(await action()); }
        catch (UnauthorizedAccessException ex) { return StatusCode(StatusCodes.Status403Forbidden, new { error = ex.Message }); }
        catch (DomainException ex) { return BadRequest(new { error = ex.Message }); }
    }

    protected ActionResult ExecuteSafe(Func<object> action)
    {
        try { return Ok(action()); }
        catch (UnauthorizedAccessException ex) { return StatusCode(StatusCodes.Status403Forbidden, new { error = ex.Message }); }
        catch (DomainException ex) { return BadRequest(new { error = ex.Message }); }
    }
}
