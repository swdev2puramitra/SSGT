using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using WebApp.Models;

namespace WebApp.Services.Pdf
{
    public sealed class TaxAmountReportPdfService
    {
        public TaxAmountReportPdfService()
        {
            QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
        }

        public byte[] GeneratePdf(TaxAmountReportPdfModel model)
        {
            ArgumentNullException.ThrowIfNull(model);

            var shopName = string.IsNullOrWhiteSpace(model.ShopName) ? "Sai Ganesh Traders" : model.ShopName.Trim();
            var fromText = model.FromDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture);
            var toText = model.ToDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture);
            var printDateText = model.PrintDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture);

            var doc = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(24);
                    page.DefaultTextStyle(x => x.FontSize(9.5f).FontFamily(Fonts.Arial));

                    page.Header().Column(header =>
                    {
                        header.Item().AlignCenter().Text(shopName).FontSize(18).Bold();
                        header.Item().PaddingTop(2).AlignCenter().Text("Tax Amount").FontSize(15).Bold();
                        header.Item().PaddingTop(6).PaddingBottom(6).AlignCenter().Text(text =>
                        {
                            text.Span("From   ").FontSize(9.5f);
                            text.Span(fromText).FontSize(9.5f);
                            text.Span("          To   ").FontSize(9.5f);
                            text.Span(toText).FontSize(9.5f);
                        });
                    });

                    page.Content().Column(content =>
                    {
                        content.Item().Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.ConstantColumn(62);
                                cols.RelativeColumn(1.4f);
                                cols.RelativeColumn(1.1f);
                                cols.RelativeColumn(1.1f);
                                cols.RelativeColumn(1.1f);
                                cols.RelativeColumn(1.1f);
                            });

                            table.Header(header =>
                            {
                                header.Cell().Border(0.75f).BorderColor(Colors.Black).Padding(4).AlignRight().Text("Tax Rate").Bold();
                                header.Cell().Border(0.75f).BorderColor(Colors.Black).Padding(4).AlignRight().Text("Taxable Amount").Bold();
                                header.Cell().Border(0.75f).BorderColor(Colors.Black).Padding(4).AlignRight().Text("CGST").Bold();
                                header.Cell().Border(0.75f).BorderColor(Colors.Black).Padding(4).AlignRight().Text("SGST").Bold();
                                header.Cell().Border(0.75f).BorderColor(Colors.Black).Padding(4).AlignRight().Text("IGST").Bold();
                                header.Cell().Border(0.75f).BorderColor(Colors.Black).Padding(4).AlignRight().Text("Total").Bold();
                            });

                            if (model.Groups.Count == 0)
                            {
                                table.Cell().ColumnSpan(6).BorderBottom(0.5f).BorderColor(Colors.Grey.Medium)
                                    .Padding(12).AlignCenter().Text("No tax records found for the selected date range.").FontColor(Colors.Grey.Darken1);
                            }
                            else
                            {
                                foreach (var group in model.Groups)
                                {
                                    var billDateText = group.CreatedDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture);

                                    table.Cell().ColumnSpan(6).BorderBottom(0.75f).BorderColor(Colors.Black)
                                        .PaddingTop(6).PaddingBottom(4).Column(info =>
                                        {
                                            info.Item().Row(row =>
                                            {
                                                row.RelativeItem().Text(t =>
                                                {
                                                    t.Span("Bill No. :   ").Bold();
                                                    t.Span(group.BillNo);
                                                });
                                                row.RelativeItem().Text(t =>
                                                {
                                                    t.Span("Bill Date :   ").Bold();
                                                    t.Span(billDateText);
                                                });
                                            });
                                            info.Item().PaddingTop(2).Row(row =>
                                            {
                                                row.RelativeItem().Text(t =>
                                                {
                                                    t.Span("Name :   ").Bold();
                                                    t.Span(group.Name);
                                                });
                                                row.RelativeItem().Text(t =>
                                                {
                                                    t.Span("GST No. :   ").Bold();
                                                    t.Span(group.CustGstin);
                                                });
                                            });
                                        });

                                    foreach (var item in group.Rows)
                                    {
                                        var gstText = item.Gst.HasValue && item.Gst.Value > 0m
                                            ? item.Gst.Value.ToString("0.00", CultureInfo.InvariantCulture)
                                            : string.Empty;
                                        var cgstText = item.Cgst > 0m ? item.Cgst.ToString("0.00", CultureInfo.InvariantCulture) : string.Empty;
                                        var sgstText = item.Sgst > 0m ? item.Sgst.ToString("0.00", CultureInfo.InvariantCulture) : string.Empty;
                                        var igstText = item.Igst > 0m ? item.Igst.ToString("0.00", CultureInfo.InvariantCulture) : string.Empty;
                                        var totalText = item.Total > 0m ? item.Total.ToString("0.00", CultureInfo.InvariantCulture) : string.Empty;

                                        table.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignRight().Text(gstText);
                                        table.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignRight().Text(item.TaxableAmount.ToString("0.00", CultureInfo.InvariantCulture));
                                        table.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignRight().Text(cgstText);
                                        table.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignRight().Text(sgstText);
                                        table.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignRight().Text(igstText);
                                        table.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignRight().Text(totalText);
                                    }
                                }

                                table.Cell().Padding(4).Text("Total").Bold();
                                table.Cell().Padding(4).AlignRight().Text(model.TotalTaxableAmount.ToString("N2", CultureInfo.InvariantCulture)).Bold();
                                table.Cell().Padding(4).AlignRight().Text(model.TotalCgst.ToString("N2", CultureInfo.InvariantCulture)).Bold();
                                table.Cell().Padding(4).AlignRight().Text(model.TotalSgst.ToString("N2", CultureInfo.InvariantCulture)).Bold();
                                table.Cell().Padding(4).AlignRight().Text(model.TotalIgst.ToString("N2", CultureInfo.InvariantCulture)).Bold();
                                table.Cell().Padding(4).AlignRight().Text(model.GrandTotal > 0m ? model.GrandTotal.ToString("N2", CultureInfo.InvariantCulture) : string.Empty).Bold();
                            }
                        });
                    });

                    page.Footer().PaddingTop(8).Row(row =>
                    {
                        row.RelativeItem().AlignCenter().Text(text =>
                        {
                            text.Span($"Print Date   {printDateText}     ").FontSize(9);
                            text.Span("Page ").FontSize(9);
                            text.CurrentPageNumber().FontSize(9);
                            text.Span(" of ").FontSize(9);
                            text.TotalPages().FontSize(9);
                        });
                    });
                });
            });

            return doc.GeneratePdf();
        }
    }
}

