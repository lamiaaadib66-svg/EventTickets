using EventTickets.Core.Models;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace EventTickets.Core.Services;

public static class QrService
{
    public static byte[] Png(string text)
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(text, QRCodeGenerator.ECCLevel.Q);
        return new PngByteQRCode(data).GetGraphic(10);
    }
    public static string DataUri(string text) => "data:image/png;base64," + Convert.ToBase64String(Png(text));
}

public class PdfService
{
    public PdfService() { QuestPDF.Settings.License = LicenseType.Community; }

    /// <summary>Un billet (une page) par place, chacun avec son QR Code unique.
    /// La réservation doit être chargée avec Customer et Tickets.SeatCategory.Event.</summary>
    public byte[] CreateTicketsPdf(Reservation r)
    {
        if (r.Tickets.Count == 0) throw new InvalidOperationException("Aucun billet dans cette réservation.");
        return Document.Create(doc =>
        {
            foreach (var t in r.Tickets)
            {
                var cat = t.SeatCategory!; var ev = cat.Event!;
                var qr = QrService.Png(t.Code);
                doc.Page(p =>
                {
                    p.Size(PageSizes.A5.Landscape());
                    p.Margin(25);
                    p.DefaultTextStyle(x => x.FontSize(11));
                    p.Header().Column(h =>
                    {
                        h.Item().Text(ev.Title).FontSize(22).Bold().FontColor(Colors.Indigo.Darken3);
                        h.Item().Text($"{ev.Type} — {ev.Venue}").FontSize(12).FontColor(Colors.Grey.Darken2);
                    });
                    p.Content().PaddingVertical(15).Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Spacing(7);
                            Line(c, "Date", Fmt.Date(ev.StartDate));
                            Line(c, "Catégorie", cat.Label);
                            Line(c, "Prix", Fmt.Money(cat.Price));
                            Line(c, "Titulaire", r.Customer?.FullName ?? "");
                            Line(c, "Réservation", r.Reference);
                        });
                        row.ConstantItem(150).Column(c =>
                        {
                            c.Item().Image(qr);
                            c.Item().AlignCenter().Text(t.Code).FontSize(8);
                        });
                    });
                    p.Footer().AlignCenter().Text("Présentez ce QR Code à l'entrée — un billet n'est valable qu'une seule fois.")
                        .FontSize(8).FontColor(Colors.Grey.Darken1);
                });
            }
        }).GeneratePdf();
    }

    private static void Line(ColumnDescriptor c, string label, string value)
        => c.Item().Text(t => { t.Span(label + " : ").SemiBold(); t.Span(value); });
}
