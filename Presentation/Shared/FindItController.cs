using FindIt.Business.Common;
using FindIt.Presentation.Filters;
using Microsoft.AspNetCore.Mvc;

namespace FindIt.Presentation.Shared
{
    // Base class of the FindIt controllers: maps business results to the HTTP codes of M2 Section 4.
    public abstract class FindItController : Controller
    {
        protected Actor CurrentActor => User.ToActor();

        protected string CurrentUserId => User.UserId();

        protected void Toast(string? message, string type = "success")
        {
            if (string.IsNullOrWhiteSpace(message) == false)
            {
                TempData["Toast"] = message;
                TempData["ToastType"] = type;
            }
        }

        // 303 See Other, as written in the interface table (IF1, IF3, IF4, IF5).
        protected IActionResult SeeOther(string url)
        {
            Response.Headers.Location = url;
            return StatusCode(StatusCodes.Status303SeeOther);
        }

        // 400, 403, 404, 409 or 413. The status page shows the message (re-executed in the same request).
        protected IActionResult Failure(ServiceResult result)
        {
            HttpContext.Items["StatusMessage"] = result.Message;
            return StatusCode(ToHttpStatus(result.Status));
        }

        protected static int ToHttpStatus(ResultStatus status) => status switch
        {
            ResultStatus.Invalid => StatusCodes.Status400BadRequest,
            ResultStatus.NotFound => StatusCodes.Status404NotFound,
            ResultStatus.Forbidden => StatusCodes.Status403Forbidden,
            ResultStatus.Conflict => StatusCodes.Status409Conflict,
            ResultStatus.PayloadTooLarge => StatusCodes.Status413PayloadTooLarge,
            _ => StatusCodes.Status500InternalServerError
        };
    }
}
