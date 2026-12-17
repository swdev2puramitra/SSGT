namespace WebApp.Models;

public sealed class TaxAmountReportSpRow
{
    public long? RNo { get; set; }

    public long BillId { get; set; }

    public string? BillNo { get; set; }

    public DateTime CreatedDate { get; set; }

    public string? Name { get; set; }

    public string? CustGSTIN { get; set; }

    public decimal? GST { get; set; }

    public decimal? TaxableAmount { get; set; }

    public decimal? CGST { get; set; }

    public decimal? SGST { get; set; }

    public decimal? IGST { get; set; }

    public decimal? Total { get; set; }
}

public sealed class TaxAmountReportRowDto
{
    public long BillId { get; set; }

    public string BillNo { get; set; } = string.Empty;

    public DateTime CreatedDate { get; set; }

    public string Name { get; set; } = string.Empty;

    public string CustGstin { get; set; } = string.Empty;

    public decimal? Gst { get; set; }

    public decimal TaxableAmount { get; set; }

    public decimal Cgst { get; set; }

    public decimal Sgst { get; set; }

    public decimal Igst { get; set; }

    public decimal Total { get; set; }
}

public sealed class TaxAmountReportGroupDto
{
    public long BillId { get; set; }

    public string BillNo { get; set; } = string.Empty;

    public DateTime CreatedDate { get; set; }

    public string Name { get; set; } = string.Empty;

    public string CustGstin { get; set; } = string.Empty;

    public IReadOnlyList<TaxAmountReportRowDto> Rows { get; set; } = Array.Empty<TaxAmountReportRowDto>();
}

public sealed class TaxAmountReportResponseDto
{
    public string ShopName { get; set; } = string.Empty;

    public IReadOnlyList<TaxAmountReportRowDto> Data { get; set; } = Array.Empty<TaxAmountReportRowDto>();

    public decimal TotalTaxableAmount { get; set; }

    public decimal TotalCgst { get; set; }

    public decimal TotalSgst { get; set; }

    public decimal TotalIgst { get; set; }

    public decimal GrandTotal { get; set; }
}

public sealed class TaxAmountReportPdfModel
{
    public string ShopName { get; set; } = string.Empty;

    public DateTime FromDate { get; set; }

    public DateTime ToDate { get; set; }

    public DateTime PrintDate { get; set; }

    public IReadOnlyList<TaxAmountReportGroupDto> Groups { get; set; } = Array.Empty<TaxAmountReportGroupDto>();

    public decimal TotalTaxableAmount { get; set; }

    public decimal TotalCgst { get; set; }

    public decimal TotalSgst { get; set; }

    public decimal TotalIgst { get; set; }

    public decimal GrandTotal { get; set; }
}

