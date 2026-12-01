using System.ComponentModel.DataAnnotations;
using FindIt.Business.Claims;
using FindIt.Business.Common;
using FindIt.Business.Reports;
using FindIt.Persistence.Entities;
using FindIt.Presentation.Filters;
using FindIt.Presentation.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FindIt.Presentation.Claims
{
    // ClaimController (M2): student page to submit a claim (FR6, IF3) and to follow his claims (FR12).
    [Authorize(Policy = Policies.StudentOnly)]
    public class ClaimController : FindItController
    {
        private readonly IClaimService _claimService;
        private readonly IReportService _reportService;

        public ClaimController(IClaimService claimService, IReportService reportService)
        {
            _claimService = claimService;
            _reportService = reportService;
        }

        [HttpGet("items/{id:int}/claim")]
        public async Task<IActionResult> Create(int id)
        {
            ItemPublicView? item = await _reportService.GetPublicAsync(id, CurrentUserId);

            if (item == null)
            {
                return Failure(ServiceResult.NotFound("This item does not exist."));
            }

            return View(new ClaimFormViewModel { Item = item });
        }

        // IF3: POST /items/{id}/claims
        [HttpPost("items/{id:int}/claims")]
        public async Task<IActionResult> Create(int id, ClaimFormModel form)
        {
            ItemPublicView? item = await _reportService.GetPublicAsync(id, CurrentUserId);

            if (item == null)
            {
                return Failure(ServiceResult.NotFound("This item does not exist."));
            }

            if (ModelState.IsValid == false)
            {
                Response.StatusCode = StatusCodes.Status400BadRequest;
                return View(new ClaimFormViewModel { Item = item, Form = form });
            }

            ServiceResult<int> result = await _claimService.SubmitAsync(id, form.ProofDescription!, CurrentActor);

            if (result.Status == ResultStatus.Invalid)
            {
                ModelState.AddModelError(string.Empty, result.Message ?? "Invalid claim.");
                Response.StatusCode = StatusCodes.Status400BadRequest;
                return View(new ClaimFormViewModel { Item = item, Form = form });
            }

            if (result.Succeeded == false)
            {
                return Failure(result);
            }

            Toast("Your claim was sent to campus security. You will get an email when it is decided.");
            return SeeOther($"/items/{id}");
        }

        // FR12: the student's own claims only
        [HttpGet("claims/mine")]
        public async Task<IActionResult> Mine()
        {
            List<MyClaimRow> claims = await _claimService.GetMyClaimsAsync(CurrentUserId);
            return View(claims);
        }
    }

    public class ClaimFormModel
    {
        [Required(ErrorMessage = "Please describe what proves the item is yours.")]
        [StringLength(1000, MinimumLength = 10, ErrorMessage = "Use 10 to 1000 characters.")]
        [Display(Name = "Proof of ownership")]
        public string? ProofDescription { get; set; }
    }

    public class ClaimFormViewModel
    {
        public ItemPublicView Item { get; set; } = default!;

        public ClaimFormModel Form { get; set; } = new();
    }
}
