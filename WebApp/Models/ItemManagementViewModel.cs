using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace WebApp.Models;

public sealed class ItemManagementViewModel
{
    public int? EditId { get; set; }

    [Required(ErrorMessage = "Enter an item code.")]
    [StringLength(15, ErrorMessage = "Item code cannot exceed 15 characters.")]
    [Display(Name = "Item Code")]
    public string ItemCode { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter an item name.")]
    [StringLength(100, ErrorMessage = "Item name cannot exceed 100 characters.")]
    [Display(Name = "Item Name")]
    public string ItemName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Select an item type.")]
    [Range(1, int.MaxValue, ErrorMessage = "Select an item type.")]
    public int? ItemTypeId { get; set; }

    [Required(ErrorMessage = "Select a company.")]
    [Range(1, int.MaxValue, ErrorMessage = "Select a company.")]
    public int? CompanyId { get; set; }

    [Required(ErrorMessage = "Select a category.")]
    [Range(1, int.MaxValue, ErrorMessage = "Select a category.")]
    public int? CategoryId { get; set; }

    [Required(ErrorMessage = "Select a subcategory.")]
    [Range(1, int.MaxValue, ErrorMessage = "Select a subcategory.")]
    public int? SubCategoryId { get; set; }

    [Required(ErrorMessage = "Select a conversion.")]
    [Range(1, int.MaxValue, ErrorMessage = "Select a conversion.")]
    public int? ConversionId { get; set; }

    [Required(ErrorMessage = "Select an HSN code.")]
    [Range(1, int.MaxValue, ErrorMessage = "Select an HSN code.")]
    public int? HsnId { get; set; }

    [Range(typeof(decimal), "0", "99999999.99", ErrorMessage = "Wholesale price must be between 0 and 99,999,999.99.")]
    [Display(Name = "Wholesale")]
    public decimal? WholeSalePrice { get; set; }

    [Range(typeof(decimal), "0", "99999999.99", ErrorMessage = "Semi-wholesale price must be between 0 and 99,999,999.99.")]
    [Display(Name = "Semi Wholesale")]
    public decimal? SemiWholeSalePrice { get; set; }

    [Range(typeof(decimal), "0", "99999999.99", ErrorMessage = "Retail price must be between 0 and 99,999,999.99.")]
    [Display(Name = "Retail")]
    public decimal? RetailPrice { get; set; }

    public bool IsActive { get; set; } = true;

    public string? QuantitiesJson { get; set; }

    public string? Message { get; set; }

    public bool IsSuccess { get; set; }

    [ValidateNever] public IReadOnlyList<ItemFormOptionViewModel> Companies { get; set; } = Array.Empty<ItemFormOptionViewModel>();
    [ValidateNever] public IReadOnlyList<ItemFormOptionViewModel> ItemTypes { get; set; } = Array.Empty<ItemFormOptionViewModel>();
    [ValidateNever] public IReadOnlyList<ItemFormOptionViewModel> Categories { get; set; } = Array.Empty<ItemFormOptionViewModel>();
    [ValidateNever] public IReadOnlyList<ItemFormSubCategoryOptionViewModel> SubCategories { get; set; } = Array.Empty<ItemFormSubCategoryOptionViewModel>();
    [ValidateNever] public IReadOnlyList<ItemFormOptionViewModel> Conversions { get; set; } = Array.Empty<ItemFormOptionViewModel>();
    [ValidateNever] public IReadOnlyList<ItemFormHsnOptionViewModel> Hsns { get; set; } = Array.Empty<ItemFormHsnOptionViewModel>();
    [ValidateNever] public IReadOnlyList<ItemQuantityRowViewModel> Quantities { get; set; } = Array.Empty<ItemQuantityRowViewModel>();
}

public sealed class ItemFormOptionViewModel
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public decimal? SemiWholeSaleMargin { get; init; }
    public decimal? RetailMargin { get; init; }
}

public sealed class ItemFormSubCategoryOptionViewModel
{
    public int Id { get; init; }
    public int? CategoryId { get; init; }
    public string Name { get; init; } = string.Empty;
}

public sealed class ItemFormHsnOptionViewModel
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
}

public sealed class ItemQuantityRowViewModel
{
    public int ItemTypeId { get; set; }
    public string ItemTypeName { get; set; } = string.Empty;
    public int? Quantity { get; set; }
    public decimal WholeSale { get; set; }
    public decimal SemiWholeSale { get; set; }
    public decimal Retail { get; set; }
}
