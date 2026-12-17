using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace WebApp.Models;

public sealed class ItemConversionManagementViewModel
{
    public int? EditId { get; set; }

    [Required(ErrorMessage = "Enter a conversion name.")]
    [StringLength(50, ErrorMessage = "Conversion name cannot exceed 50 characters.")]
    [Display(Name = "Conversion Name")]
    public string ConversionName { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public string? Search { get; set; }

    public string? ItemsJson { get; set; }

    public string? Message { get; set; }

    public bool IsSuccess { get; set; }

    [ValidateNever]
    public IReadOnlyList<ItemConversionListRowViewModel> Conversions { get; set; } = Array.Empty<ItemConversionListRowViewModel>();

    [ValidateNever]
    public IReadOnlyList<ItemConversionItemTypeViewModel> ItemTypes { get; set; } = Array.Empty<ItemConversionItemTypeViewModel>();

    [ValidateNever]
    public IReadOnlyList<ItemConversionEntryViewModel> Items { get; set; } = Array.Empty<ItemConversionEntryViewModel>();
}

public sealed class ItemConversionListRowViewModel
{
    public int Id { get; init; }
    public string ConversionName { get; init; } = string.Empty;
    public bool IsActive { get; init; }
}

public sealed class ItemConversionItemTypeViewModel
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
}

public sealed class ItemConversionEntryViewModel
{
    public int SlNo { get; set; }
    public int ItemTypeId { get; set; }
    public string? ItemTypeName { get; set; }
    public int ItemOrder { get; set; }
}
