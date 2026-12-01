using System.ComponentModel.DataAnnotations;
using FindIt.Business.Claims;
using FindIt.Business.Common;
using FindIt.Business.Reports;
using FindIt.Presentation.Filters;
using FindIt.Presentation.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FindIt.Presentation.Security
{
    // SecurityController (M2): record private details, claim queue next to the private details,
    // decide, mark Returned (FR3, FR7, FR8, IF4, IF5). Every action requires the Security role.
    [Authorize(Policy = Policies.SecurityOnly)]
    public class SecurityController : FindItController
    {
        private readonly IClaimService _claimService;
        private readonly IReportService _reportService;

        public SecurityController(IClaimService claimService, IReportService reportService)
        {
            _claimService = claimService;
            _reportService = reportService;
        }

        [HttpGet("security/claims")]
        public async Task<IActionResult> Claims()
        {
            ServiceResult<List<ClaimQueueRow>> result = await _claimService.GetPendingQueueAsync(CurrentActor);
            return result.Succeeded ? View(result.Value) : Failure(result);
        }

        [HttpGet("security/claims/{id:int}")]
        public async Task<IActionResult> Review(int id)
        {
            ServiceResult<ClaimReviewView> result = await _claimService.GetForReviewAsync(id, CurrentActor);

            if (result.Succeeded == false)
            {
                return Failure(result);
            }

            return View(new ReviewViewModel { Review = result.Value! });
        }

        // IF4: POST /security/claims/{id}/decision
        [HttpPost("security/claims/{id:int}/decision")]
        public async Task<IActionResult> Decide(int id, DecisionFormModel form)
        {
            if (ModelState.IsValid == false || form.Decision == null)
            {
                return await ReviewWithErrorAsync(id, form, "Choose Approve or Reject and write the reason.");
            }

            ServiceResult result = await _claimService.DecideAsync(id, form.Decision.Value, form.Reason!, CurrentActor);

            if (result.Status == ResultStatus.Invalid)
            {
                return await ReviewWithErrorAsync(id, form, result.Message);
            }

            if (result.Succeeded == false)
            {
                return Failure(result); // 403, 404 or 409 (already decided)
            }

            Toast(result.Message, form.Decision == ClaimDecision.Approve ? "success" : "info");
            return SeeOther("/security/claims");
        }

        [HttpGet("security/items")]
        public async Task<IActionResult> Items(SecurityItemFilter filter = SecurityItemFilter.NeedsDetails)
        {
            ServiceResult<List<SecurityItemRow>> result = await _reportService.GetFoundItemsAsync(filter, CurrentActor);

            if (result.Succeeded == false)
            {
                return Failure(result);
            }

            ReportStats stats = await _reportService.GetStatsAsync();
            return View(new SecurityItemsViewModel { Filter = filter, Items = result.Value!, Stats = stats });
        }

        [HttpGet("security/items/{id:int}")]
        public async Task<IActionResult> Item(int id)
        {
            ServiceResult<ItemPrivateView> item = await _reportService.GetPrivateViewAsync(id, CurrentActor);

            if (item.Succeeded == false)
            {
                return Failure(item);
            }

            ServiceResult<List<ClaimSummary>> claims = await _claimService.GetClaimsForItemAsync(id, CurrentActor);

            SecurityItemViewModel model = new SecurityItemViewModel
            {
                View = item.Value!,
                Claims = claims.Value ?? new List<ClaimSummary>(),
                Details = new PrivateDetailsFormModel
                {
                    Contents = item.Value!.PrivateDetails?.Contents,
                    DistinguishingMarks = item.Value.PrivateDetails?.DistinguishingMarks
                }
            };

            return View(model);
        }

        // FR3
        [HttpPost("security/items/{id:int}/details")]
        public async Task<IActionResult> Details(int id, PrivateDetailsFormModel details)
        {
            if (ModelState.IsValid == false)
            {
                Toast("Please fill in both private fields.", "error");
                return SeeOther($"/security/items/{id}");
            }

            ServiceResult result = await _reportService.RecordPrivateDetailsAsync(id, details.Contents!, details.DistinguishingMarks!, CurrentActor);

            if (result.Status == ResultStatus.Invalid)
            {
                Toast(result.Message, "error");
                return SeeOther($"/security/items/{id}");
            }

            if (result.Succeeded == false)
            {
                return Failure(result);
            }

            Toast(result.Message);
            return SeeOther($"/security/items/{id}");
        }

        // IF5: POST /security/items/{id}/return
        [HttpPost("security/items/{id:int}/return")]
        public async Task<IActionResult> Return(int id)
        {
            ServiceResult result = await _claimService.MarkReturnedAsync(id, CurrentActor);

            if (result.Succeeded == false)
            {
                return Failure(result); // 403, 404 or 409 (no approved claim / already returned)
            }

            Toast(result.Message);
            return SeeOther($"/security/items/{id}");
        }

        private async Task<IActionResult> ReviewWithErrorAsync(int id, DecisionFormModel form, string? message)
        {
            ServiceResult<ClaimReviewView> review = await _claimService.GetForReviewAsync(id, CurrentActor);

            if (review.Succeeded == false)
            {
                return Failure(review);
            }

            ModelState.AddModelError(string.Empty, message ?? "Invalid decision.");
            Response.StatusCode = StatusCodes.Status400BadRequest;
            return View("Review", new ReviewViewModel { Review = review.Value!, Form = form });
        }
    }

    public class DecisionFormModel
    {
        [Required(ErrorMessage = "Choose Approve or Reject.")]
        public ClaimDecision? Decision { get; set; }

        [Required(ErrorMessage = "Please write the reason. The student will read it.")]
        [StringLength(1000, ErrorMessage = "Use at most 1000 characters.")]
        public string? Reason { get; set; }
    }

    public class PrivateDetailsFormModel
    {
        [Required]
        [StringLength(1000)]
        public string? Contents { get; set; }

        [Required]
        [StringLength(1000)]
        [Display(Name = "Distinguishing marks")]
        public string? DistinguishingMarks { get; set; }
    }

    public class ReviewViewModel
    {
        public ClaimReviewView Review { get; set; } = default!;

        public DecisionFormModel Form { get; set; } = new();
    }

    public class SecurityItemsViewModel
    {
        public SecurityItemFilter Filter { get; set; }

        public List<SecurityItemRow> Items { get; set; } = new();

        public ReportStats Stats { get; set; } = default!;
    }

    public class SecurityItemViewModel
    {
        public ItemPrivateView View { get; set; } = default!;

        public List<ClaimSummary> Claims { get; set; } = new();

        public PrivateDetailsFormModel Details { get; set; } = new();
    }
}
