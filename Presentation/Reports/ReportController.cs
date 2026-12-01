using System.ComponentModel.DataAnnotations;
using FindIt.Business.Categories;
using FindIt.Business.Claims;
using FindIt.Business.Common;
using FindIt.Business.Reports;
using FindIt.Persistence.Entities;
using FindIt.Presentation.Filters;
using FindIt.Presentation.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FindIt.Presentation.Reports
{
    // ReportController (M2): report form and item details page (FR2, FR5, IF1, QAS8).
    public class ReportController : FindItController
    {
        private readonly IReportService _reportService;
        private readonly ICategoryService _categoryService;
        private readonly IClaimService _claimService;

        public ReportController(IReportService reportService, ICategoryService categoryService, IClaimService claimService)
        {
            _reportService = reportService;
            _categoryService = categoryService;
            _claimService = claimService;
        }

        [HttpGet("items/new")]
        [Authorize(Policy = Policies.StudentOnly)]
        public async Task<IActionResult> Create(ItemType type = ItemType.Found)
        {
            ReportFormModel form = new ReportFormModel { Type = type, EventDate = DateTime.Today };
            return View(await BuildFormAsync(form));
        }

        // IF1: POST /items
        [HttpPost("items")]
        [Authorize(Policy = Policies.StudentOnly)]
        [RequestSizeLimit(25 * 1024 * 1024)]
        public async Task<IActionResult> Create(ReportFormModel form)
        {
            if (ModelState.IsValid == false)
            {
                Response.StatusCode = StatusCodes.Status400BadRequest;
                return View(await BuildFormAsync(form));
            }

            ServiceResult<int> result = await _reportService.CreateAsync(
                new CreateReportInput(form.Type, form.CategoryId!.Value, form.Description!, form.Location!, form.EventDate!.Value, form.Photo),
                CurrentActor);

            if (result.Succeeded == false)
            {
                // 400 or 413, shown on the same form so the student can fix it (QAS8).
                ModelState.AddModelError(result.Status == ResultStatus.PayloadTooLarge ? "Form.Photo" : string.Empty, result.Message ?? "Invalid input.");
                Response.StatusCode = ToHttpStatus(result.Status);
                return View(await BuildFormAsync(form));
            }

            Toast(form.Type == ItemType.Found
                ? "Thank you! Your found-item report is saved. Please hand the item to the security office."
                : "Your lost-item report is saved. We will show it to everyone who searches.");

            return SeeOther($"/items/{result.Value}");
        }

        // FR5: public fields only
        [HttpGet("items/{id:int}")]
        public async Task<IActionResult> Details(int id)
        {
            ItemPublicView? item = await _reportService.GetPublicAsync(id, CurrentUserId);

            if (item == null)
            {
                return Failure(ServiceResult.NotFound("This item does not exist."));
            }

            ItemDetailsViewModel model = new ItemDetailsViewModel
            {
                Item = item,
                IsStudent = CurrentActor.IsStudent,
                IsSecurity = CurrentActor.IsSecurity
            };

            if (model.IsStudent)
            {
                model.MyClaim = await _claimService.GetMyLatestClaimForItemAsync(id, CurrentUserId);
                model.CanClaim = item.Type == ItemType.Found
                                 && item.Status == ItemStatus.Open
                                 && item.IsMine == false
                                 && model.MyClaim?.Status != ClaimStatus.Pending;
            }

            return View(model);
        }

        [HttpGet("items/mine")]
        [Authorize(Policy = Policies.StudentOnly)]
        public async Task<IActionResult> Mine()
        {
            return View(await _reportService.GetMyReportsAsync(CurrentUserId));
        }

        [HttpGet("photos/{fileName}")]
        public async Task<IActionResult> Photo(string fileName)
        {
            PhotoFile? photo = await _reportService.OpenPhotoAsync(fileName);

            if (photo == null)
            {
                return NotFound();
            }

            Response.Headers.CacheControl = "private, max-age=86400";
            return File(photo.Content, photo.ContentType);
        }

        private async Task<ReportFormViewModel> BuildFormAsync(ReportFormModel form)
        {
            return new ReportFormViewModel
            {
                Form = form,
                Categories = await _categoryService.GetActiveAsync(),
                MaxPhotoBytes = _reportService.MaxPhotoBytes
            };
        }
    }

    public class ReportFormModel
    {
        public ItemType Type { get; set; } = ItemType.Found;

        [Required(ErrorMessage = "Please choose a category.")]
        [Display(Name = "Category")]
        public int? CategoryId { get; set; }

        [Required(ErrorMessage = "Please describe the item.")]
        [StringLength(1000, MinimumLength = 3, ErrorMessage = "Use 3 to 1000 characters.")]
        public string? Description { get; set; }

        [Required(ErrorMessage = "Please say where it happened.")]
        [StringLength(200, ErrorMessage = "Use at most 200 characters.")]
        public string? Location { get; set; }

        [Required(ErrorMessage = "Please choose the date.")]
        [DataType(DataType.Date)]
        [Display(Name = "Date")]
        public DateTime? EventDate { get; set; }

        [Display(Name = "Photo (optional)")]
        public IFormFile? Photo { get; set; }
    }

    public class ReportFormViewModel
    {
        public ReportFormModel Form { get; set; } = new();

        public List<CategoryOption> Categories { get; set; } = new();

        public long MaxPhotoBytes { get; set; }
    }

    public class ItemDetailsViewModel
    {
        public ItemPublicView Item { get; set; } = default!;

        public MyClaimForItem? MyClaim { get; set; }

        public bool CanClaim { get; set; }

        public bool IsStudent { get; set; }

        public bool IsSecurity { get; set; }
    }
}
