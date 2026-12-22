using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using WebApp.Models;

namespace WebApp.Services.Pdf
{
    public sealed class DispatchedReportPdfService
    {
        public DispatchedReportPdfService()
        {
            QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
        }

        public byte[] GeneratePdf(DispatchedReportPdfModel model)
        {
            ArgumentNullException.ThrowIfNull(model);

            var shopName = string.IsNullOrWhiteSpace(model.ShopName) ? "Sai Ganesh Traders" : model.ShopName.Trim();
            var printDateText = model.PrintDate.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture);

            var doc = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(24);
                    page.DefaultTextStyle(x => x.FontSize(9.5f));

                    page.Header().Column(header =>
                    {
                        header.Item().AlignCenter().Text(shopName).FontSize(18).Bold();
                        header.Item().PaddingTop(2).AlignCenter().Text("Dispatch Report").FontSize(14).Bold();
                        header.Item().PaddingTop(8).PaddingBottom(6).BorderBottom(0.75f).BorderColor(Colors.Black).Column(info =>
                        {
                            info.Item().Row(row =>
                            {
                                row.RelativeItem(1.2f).Text(t =>
                                {
                                    t.Span("Invoice No: ").Bold();
                                    t.Span(model.InvoiceNo);
                                });
                                row.RelativeItem(1.8f).Text(t =>
                                {
                                    t.Span("Customer Name: ").Bold();
                                    t.Span(model.CustomerName);
                                });
                            });
                            info.Item().PaddingTop(2).Text(t =>
                            {
                                t.Span("Address: ").Bold();
                                t.Span(model.CustomerAddress);
                            });
                        });
                    });

                    page.Content().PaddingTop(8).Column(content =>
                    {
                        foreach (var group in model.Groups)
                        {
                            content.Item().PaddingTop(6).PaddingBottom(2).Text(group.GodownName).FontSize(10.5f).Bold();
                            content.Item().PaddingLeft(16).Table(table =>
                            {
                                table.ColumnsDefinition(cols =>
                                {
                                    cols.RelativeColumn(2.2f);
                                    cols.RelativeColumn(1.8f);
                                    cols.RelativeColumn(1.3f);
                                    cols.RelativeColumn(1.6f);
                                });

                                table.Header(header =>
                                {
                                    header.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).Text("Item Name").Bold();
                                    header.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).Text("Quantity in Detail").Bold();
                                    header.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).Text("Dispatched By").Bold();
                                    header.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).Text("Dispatch Date & Time").Bold();
                                });

                                foreach (var item in group.Items)
                                {
                                    var dtText = item.DispatchDateTime.ToString("dd-MMM-yyyy hh:mm tt", CultureInfo.InvariantCulture);
                                    table.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).Text(item.ItemName);
                                    table.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).Text(item.QuantityInDetail);
                                    table.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).Text(item.DispatchedUserName);
                                    table.Cell().Border(0.5f).BorderColor(Colors.Black).Padding(4).Text(dtText);
                                }
                            });
                        }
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

