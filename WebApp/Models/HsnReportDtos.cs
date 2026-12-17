namespace WebApp.Models;

public sealed class HsnReportSpRow
{
    public string? TypeName { get; set; }

    public int? Quantity { get; set; }

    public decimal? InvoicePrice { get; set; }

    public string? HSNCode { get; set; }
}

public sealed class HsnReportRowDto
{
    public string HsnCode { get; set; } = string.Empty;

    public string TypeName { get; set; } = string.Empty;

    public int Quantity { get; set; }

    public decimal InvoicePrice { get; set; }
}

public sealed class HsnReportGroupDto
{
    public string HsnCode { get; set; } = string.Empty;

    public IReadOnlyList<HsnReportRowDto> Items { get; set; } = Array.Empty<HsnReportRowDto>();

    public decimal HsnTotal { get; set; }
}

public sealed class HsnReportResponseDto
{
    public string ShopName { get; set; } = string.Empty;

    public DateTime FromDate { get; set; }

    public DateTime ToDate { get; set; }

    public IReadOnlyList<HsnReportRowDto> Data { get; set; } = Array.Empty<HsnReportRowDto>();

    public decimal TotalInvoicePrice { get; set; }
}

public sealed class HsnReportPdfModel
{
    public string ShopName { get; set; } = string.Empty;

    public DateTime FromDate { get; set; }

    public DateTime ToDate { get; set; }

    public DateTime PrintDate { get; set; }

    public IReadOnlyList<HsnReportGroupDto> Groups { get; set; } = Array.Empty<HsnReportGroupDto>();

    public decimal GrandTotal { get; set; }
}

