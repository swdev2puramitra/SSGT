using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace WebApp.Models;

public sealed class HsnManagementViewModel
{
    public long? EditId { get; set; }

    [Required(ErrorMessage = "Enter an HSN code.")]
    [StringLength(50, ErrorMessage = "HSN code cannot exceed 50 characters.")]
    [Display(Name = "HSN Code")]
    public string HsnCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter the CGST rate.")]
    [Range(typeof(decimal), "0", "100", ErrorMessage = "CGST must be between 0 and 100.")]
    public decimal? Cgst { get; set; }

    [Required(ErrorMessage = "Enter the SGST rate.")]
    [Range(typeof(decimal), "0", "100", ErrorMessage = "SGST must be between 0 and 100.")]
    public decimal? Sgst { get; set; }

    [Required(ErrorMessage = "Enter the IGST rate.")]
    [Range(typeof(decimal), "0", "100", ErrorMessage = "IGST must be between 0 and 100.")]
    public decimal? Igst { get; set; }

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;

    public string? Search { get; set; }

    public string? Message { get; set; }

    public bool IsSuccess { get; set; }

    [ValidateNever]
    public IReadOnlyList<HsnManagementRowViewModel> Hsns { get; set; } =
        Array.Empty<HsnManagementRowViewModel>();
}

public sealed class HsnManagementRowViewModel
{
    public long Id { get; init; }

    public string HsnCode { get; init; } = string.Empty;

    public decimal Cgst { get; init; }

    public decimal Sgst { get; init; }

    public decimal Igst { get; init; }

    public bool IsActive { get; init; }
}
