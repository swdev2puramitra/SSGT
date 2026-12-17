using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using WebApp.Models;

namespace WebApp.Services.Pdf
{
    public sealed class HsnReportPdfService
    {
        public HsnReportPdfService()
        {
            QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
        }

        public byte[] GeneratePdf(HsnReportPdfModel model)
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
                    page.DefaultTextStyle(x => x.FontSize(10).FontFamily(Fonts.Arial));

                    page.Header().Column(header =>
                    {
                        header.Item().AlignCenter().Text(shopName).FontSize(18).Bold();
                        header.Item().PaddingTop(2).AlignCenter().Text("HSN").FontSize(16).Bold();
                        header.Item().PaddingTop(6).PaddingBottom(6).Row(row =>
                        {
                            row.RelativeItem().AlignCenter().Text(text =>
                            {
                                text.Span("From   ").FontSize(9.5f);
                                text.Span(fromText).FontSize(9.5f);
                                text.Span("          To   ").FontSize(9.5f);
                                text.Span(toText).FontSize(9.5f);
                            });
                        });
                    });

                    page.Content().Column(content =>
                    {
                        content.Item().Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.ConstantColumn(90);
                                cols.RelativeColumn(2);
                                cols.ConstantColumn(90);
                                cols.ConstantColumn(120);
                            });

                            table.Header(header =>
                            {
                                header.Cell().BorderBottom(0.75f).BorderColor(Colors.Black).Padding(4).Text(string.Empty);
                                header.Cell().Border(0.75f).BorderColor(Colors.Black).Padding(4).Text("Item Type").Bold();
                                header.Cell().Border(0.75f).BorderColor(Colors.Black).Padding(4).AlignRight().Text("Quantity").Bold();
                                header.Cell().Border(0.75f).BorderColor(Colors.Black).Padding(4).AlignRight().Text("Invoice Price").Bold();
                            });

                            if (model.Groups.Count == 0)
                            {
                                table.Cell().ColumnSpan(4).BorderBottom(0.5f).BorderColor(Colors.Grey.Medium)
                                    .Padding(12).AlignCenter().Text("No HSN records found for the selected date range.").FontColor(Colors.Grey.Darken1);
                            }
                            else
                            {
                                foreach (var group in model.Groups)
                                {
                                    var hsnLabel = string.IsNullOrWhiteSpace(group.HsnCode) ? "-" : group.HsnCode;

                                    table.Cell().ColumnSpan(4).BorderBottom(0.75f).BorderColor(Colors.Black)
                                        .PaddingVertical(4).PaddingHorizontal(2)
                                        .Text(text =>
                                        {
                                            text.Span("HSN Code :   ").Bold();
                                            text.Span(hsnLabel).Bold();
                                        });

                                    foreach (var item in group.Items)
                                    {
                                        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Black).Padding(4).Text(string.Empty);
                                        table.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).Text(item.TypeName);
                                        table.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignRight().Text(item.Quantity.ToString(CultureInfo.InvariantCulture));
                                        table.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).AlignRight().Text(item.InvoicePrice.ToString("N2", CultureInfo.InvariantCulture));
                                    }

                                    table.Cell().BorderBottom(0.75f).BorderColor(Colors.Black).Padding(4).Text(string.Empty);
                                    table.Cell().ColumnSpan(2).BorderBottom(0.75f).BorderColor(Colors.Black).Padding(4).AlignCenter().Text("HSN Total").Bold();
                                    table.Cell().Border(0.5f).BorderBottom(0.75f).BorderColor(Colors.Black).Padding(4).AlignRight().Text(group.HsnTotal.ToString("N2", CultureInfo.InvariantCulture));
                                }

                                table.Cell().Padding(4).Text(string.Empty);
                                table.Cell().ColumnSpan(2).Padding(4).AlignCenter().Text("Total").Bold();
                                table.Cell().Padding(4).AlignRight().Text(model.GrandTotal.ToString("N2", CultureInfo.InvariantCulture));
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

