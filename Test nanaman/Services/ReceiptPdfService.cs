using System.Globalization;
using System.Text;

namespace Main_Application.Services;

public sealed class ReceiptPdfService
{
    public byte[] Generate(Order order)
    {
        ArgumentNullException.ThrowIfNull(order);

        var itemPages = order.Lines.Chunk(9).Select(items => items.ToArray()).ToList();
        if (itemPages.Count == 0)
        {
            itemPages.Add(Array.Empty<OrderLine>());
        }

        var pages = itemPages
            .Select((items, index) => BuildPageContent(order, items, index + 1, itemPages.Count))
            .ToList();

        return BuildPdf(pages);
    }

    private static byte[] BuildPageContent(Order order, IReadOnlyList<OrderLine> items, int pageNumber, int pageCount)
    {
        var content = new StringBuilder();
        var ink = (Red: 0.13, Green: 0.18, Blue: 0.34);
        var muted = (Red: 0.38, Green: 0.41, Blue: 0.45);
        var accent = (Red: 0.77, Green: 0.31, Blue: 0.22);
        var olive = (Red: 0.22, Green: 0.29, Blue: 0.17);

        DrawCircle(content, 69.5, 710, 21.5, (Red: 0.91, Green: 0.74, Blue: 0.34));
        DrawTextWithFont(content, "f.", 63, 702, 27, "/F4", olive);
        DrawTextWithFont(content, "FairField", 101, 718, 25, "/F3", olive);
        DrawText(content, "FARMERS MART", 101, 701, 7, true, olive);
        DrawTextRight(content, "ORDER INVOICE", 564, 726, 23, true, ink);
        DrawTextRight(content, "Local produce, directly from our community", 564, 703, 9, false, muted);
        DrawLine(content, 48, 665, 564, 665, (Red: 0.82, Green: 0.83, Blue: 0.81), .7);

        DrawText(content, "BILL TO", 48, 620, 12, true, ink);
        DrawFittedText(content, ToPdfText(order.CustomerName), 48, 600, 10, true, ink, 150);
        DrawFittedText(content, ToPdfText(order.Email), 48, 584, 9, false, muted, 150);
        DrawFittedText(content, ToPdfText(order.Phone), 48, 569, 9, false, muted, 150);

        DrawText(content, "SHIP TO", 230, 620, 12, true, ink);
        DrawFittedText(content, ToPdfText(order.CustomerName), 230, 600, 10, true, ink, 150);
        var shipY = 584;
        if (!string.IsNullOrWhiteSpace(order.Address))
        {
            DrawFittedText(content, ToPdfText(order.Address), 230, shipY, 9, false, muted, 150);
            shipY -= 15;
        }
        if (!string.IsNullOrWhiteSpace(order.Municipality))
        {
            DrawFittedText(content, ToPdfText(order.Municipality), 230, shipY, 9, false, muted, 150);
            shipY -= 15;
        }
        DrawFittedText(content, ToPdfText(order.DeliveryMethod), 230, shipY, 9, false, muted, 150);

        var paymentMethod = string.Equals(order.PaymentMethod, "Cash on Delivery", StringComparison.OrdinalIgnoreCase)
            ? "COD"
            : ToPdfText(order.PaymentMethod);
        DrawText(content, "ORDER #", 414, 620, 11, true, ink);
        DrawFittedTextRight(content, ToPdfText(order.Id), 564, 620, 10, false, ink, 78);
        DrawText(content, "ORDER DATE", 414, 600, 11, true, ink);
        DrawFittedTextRight(content, order.CreatedAt.ToLocalTime().ToString("dd MMM yyyy", CultureInfo.InvariantCulture), 564, 600, 9, false, ink, 78);
        DrawText(content, "PAYMENT", 414, 580, 11, true, ink);
        DrawFittedTextRight(content, paymentMethod, 564, 580, 9, false, ink, 78);
        DrawText(content, "STATUS", 414, 560, 11, true, ink);
        DrawFittedTextRight(content, ToPdfText(order.StatusText), 564, 560, 9, false, ink, 78);

        DrawLine(content, 48, 510, 564, 510, accent, 1.2);
        DrawText(content, "QTY", 64, 490, 10, true, ink);
        DrawText(content, "DESCRIPTION", 122, 490, 10, true, ink);
        DrawTextRight(content, "UNIT PRICE", 442, 490, 10, true, ink);
        DrawTextRight(content, "AMOUNT", 564, 490, 10, true, ink);
        DrawLine(content, 48, 480, 564, 480, accent, 1.2);

        var rowY = 458;
        foreach (var item in items)
        {
            DrawText(content, item.Quantity.ToString(CultureInfo.InvariantCulture), 72, rowY, 10, false, ink);
            var description = string.IsNullOrWhiteSpace(item.Unit)
                ? item.Name
                : $"{item.Name} ({item.Unit})";
            DrawFittedText(content, ToPdfText(description), 122, rowY, 10, false, ink, 185);
            DrawFittedTextRight(content, $"PHP {item.Price.ToString("N2", CultureInfo.InvariantCulture)}", 442, rowY, 9, false, ink, 100);
            DrawFittedTextRight(content, $"PHP {item.LineTotal.ToString("N2", CultureInfo.InvariantCulture)}", 564, rowY, 9, false, ink, 110);
            rowY -= 22;
        }

        if (pageNumber == pageCount)
        {
            var summaryY = Math.Max(195, rowY - 5);
            DrawText(content, "Subtotal", 400, summaryY, 10, false, muted);
            DrawFittedTextRight(content, $"PHP {order.Subtotal.ToString("N2", CultureInfo.InvariantCulture)}", 564, summaryY, 10, false, ink, 150);
            DrawText(content, "Delivery", 400, summaryY - 22, 10, false, muted);
            DrawFittedTextRight(content, order.DeliveryFee == 0 ? "FREE" : $"PHP {order.DeliveryFee.ToString("N2", CultureInfo.InvariantCulture)}", 564, summaryY - 22, 10, false, ink, 150);
            DrawLine(content, 355, summaryY - 34, 564, summaryY - 34, (Red: 0.82, Green: 0.83, Blue: 0.81), .7);
            DrawText(content, "TOTAL", 400, summaryY - 58, 15, true, ink);
            DrawFittedTextRight(content, $"PHP {order.Total.ToString("N2", CultureInfo.InvariantCulture)}", 564, summaryY - 58, 15, true, ink, 150);
            DrawLine(content, 355, summaryY - 72, 564, summaryY - 72, (Red: 0.82, Green: 0.83, Blue: 0.81), .7);

            var isCod = paymentMethod == "COD";
            var paymentStatus = isCod
                ? "COD - payment due upon delivery"
                : order.PaymentMethod is "GCash" or "Maya" or "Bank Transfer"
                    ? "Awaiting payment verification"
                    : "Payment pending";
            var paymentY = summaryY - 88;
            DrawFittedText(content, ToPdfText(paymentStatus), 355, paymentY, 9, false, muted, 209);
            if (order.PaymentMethod is "GCash" or "Maya" or "Bank Transfer")
            {
                paymentY -= 14;
                DrawFittedText(content, "Demo checkout only; no payment was processed or collected.", 355, paymentY, 8, false, muted, 209);
            }
            if (!string.IsNullOrWhiteSpace(order.Notes))
            {
                paymentY -= 14;
                DrawFittedText(content, $"Delivery note: {ToPdfText(order.Notes)}", 355, paymentY, 8, false, muted, 209);
            }

            DrawLine(content, 48, 48, 564, 48, (Red: 0.82, Green: 0.83, Blue: 0.81), .7);
            DrawText(content, "THANK YOU FOR SUPPORTING LOCAL FARMERS", 48, 29, 9, true, olive);
            DrawTextRight(content, "FAIRFIELD FARMERS MART", 564, 29, 8, true, muted);
        }
        else
        {
            DrawText(content, $"Continued on next page  |  Page {pageNumber} of {pageCount}", 48, 52, 8, false, muted);
        }

        return Encoding.ASCII.GetBytes(content.ToString());
    }

    private static void DrawText(StringBuilder content, string value, double x, double y, int size, bool bold, (double Red, double Green, double Blue) color) =>
        DrawTextWithFont(content, value, x, y, size, bold ? "/F2" : "/F1", color);

    private static void DrawTextWithFont(StringBuilder content, string value, double x, double y, int size, string font, (double Red, double Green, double Blue) color)
    {
        content.AppendLine("BT");
        content.Append(font).Append(' ').Append(size).AppendLine(" Tf");
        content.Append(color.Red.ToString("0.###", CultureInfo.InvariantCulture)).Append(' ')
            .Append(color.Green.ToString("0.###", CultureInfo.InvariantCulture)).Append(' ')
            .Append(color.Blue.ToString("0.###", CultureInfo.InvariantCulture)).AppendLine(" rg");
        content.Append(x.ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append(y.ToString("0.##", CultureInfo.InvariantCulture)).AppendLine(" Td");
        content.Append('(').Append(EscapePdfString(value)).AppendLine(") Tj");
        content.AppendLine("ET");
    }

    private static void DrawTextRight(StringBuilder content, string value, double rightX, double y, int size, bool bold, (double Red, double Green, double Blue) color)
    {
        DrawText(content, value, rightX - GetTextWidth(value, size, bold), y, size, bold, color);
    }

    private static void DrawFittedText(StringBuilder content, string value, double x, double y, int size, bool bold, (double Red, double Green, double Blue) color, double maxWidth)
    {
        DrawText(content, FitText(value, size, bold, maxWidth), x, y, size, bold, color);
    }

    private static void DrawFittedTextRight(StringBuilder content, string value, double rightX, double y, int size, bool bold, (double Red, double Green, double Blue) color, double maxWidth)
    {
        DrawTextRight(content, FitText(value, size, bold, maxWidth), rightX, y, size, bold, color);
    }

    private static string FitText(string value, int size, bool bold, double maxWidth)
    {
        if (GetTextWidth(value, size, bold) <= maxWidth)
        {
            return value;
        }

        const string ellipsis = "...";
        var fitted = new StringBuilder();
        foreach (var character in value)
        {
            if (GetTextWidth(fitted.ToString() + character + ellipsis, size, bold) > maxWidth)
            {
                break;
            }

            fitted.Append(character);
        }

        return fitted.Append(ellipsis).ToString();
    }

    private static double GetTextWidth(string value, int size, bool bold) =>
        value.Sum(character => GetGlyphWidth(character, bold)) * size / 1000d;

    private static int GetGlyphWidth(char character, bool bold) => character switch
    {
        ' ' => 278,
        'i' or 'j' or 'l' or '!' or '.' or ',' or ':' or ';' or '\'' or '|' => bold ? 278 : 222,
        'f' or 't' or 'r' => bold ? 389 : 333,
        'm' or 'w' => bold ? 833 : 778,
        'M' or 'W' => bold ? 889 : 833,
        'I' => bold ? 389 : 278,
        'A' or 'V' or 'X' or 'Y' => bold ? 722 : 667,
        'B' or 'D' or 'E' or 'F' or 'H' or 'K' or 'N' or 'P' or 'R' or 'S' or 'U' or 'Z' => bold ? 722 : 667,
        >= '0' and <= '9' => 556,
        _ => bold ? 556 : 500
    };

    private static void DrawLine(StringBuilder content, double x1, double y1, double x2, double y2, (double Red, double Green, double Blue) color, double width)
    {
        content.Append(color.Red.ToString("0.###", CultureInfo.InvariantCulture)).Append(' ')
            .Append(color.Green.ToString("0.###", CultureInfo.InvariantCulture)).Append(' ')
            .Append(color.Blue.ToString("0.###", CultureInfo.InvariantCulture)).AppendLine(" RG");
        content.Append(width.ToString("0.##", CultureInfo.InvariantCulture)).AppendLine(" w");
        content.Append(x1.ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append(y1.ToString("0.##", CultureInfo.InvariantCulture)).AppendLine(" m");
        content.Append(x2.ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append(y2.ToString("0.##", CultureInfo.InvariantCulture)).AppendLine(" l S");
    }

    private static void DrawCircle(StringBuilder content, double centerX, double centerY, double radius, (double Red, double Green, double Blue) color)
    {
        const double curve = .55228475;
        var offset = radius * curve;
        content.Append(color.Red.ToString("0.###", CultureInfo.InvariantCulture)).Append(' ')
            .Append(color.Green.ToString("0.###", CultureInfo.InvariantCulture)).Append(' ')
            .Append(color.Blue.ToString("0.###", CultureInfo.InvariantCulture)).AppendLine(" rg");
        content.Append((centerX + radius).ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append(centerY.ToString("0.##", CultureInfo.InvariantCulture)).AppendLine(" m");
        content.Append((centerX + radius).ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append((centerY + offset).ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append((centerX + offset).ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append((centerY + radius).ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append(centerX.ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append((centerY + radius).ToString("0.##", CultureInfo.InvariantCulture)).AppendLine(" c");
        content.Append((centerX - offset).ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append((centerY + radius).ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append((centerX - radius).ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append((centerY + offset).ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append((centerX - radius).ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append(centerY.ToString("0.##", CultureInfo.InvariantCulture)).AppendLine(" c");
        content.Append((centerX - radius).ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append((centerY - offset).ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append((centerX - offset).ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append((centerY - radius).ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append(centerX.ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append((centerY - radius).ToString("0.##", CultureInfo.InvariantCulture)).AppendLine(" c");
        content.Append((centerX + offset).ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append((centerY - radius).ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append((centerX + radius).ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append((centerY - offset).ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append((centerX + radius).ToString("0.##", CultureInfo.InvariantCulture)).Append(' ')
            .Append(centerY.ToString("0.##", CultureInfo.InvariantCulture)).AppendLine(" c f");
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..(maxLength - 3)] + "...";

    private static string ToPdfText(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            builder.Append(character is >= ' ' and <= '~' ? character : '?');
        }

        return builder.ToString();
    }

    private static string EscapePdfString(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
             .Replace("(", "\\(", StringComparison.Ordinal)
             .Replace(")", "\\)", StringComparison.Ordinal);

    private static byte[] BuildPdf(IReadOnlyList<byte[]> pageContents)
    {
        var objects = new List<byte[]>();
        objects.Add(Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"));

        var pageObjectIds = Enumerable.Range(0, pageContents.Count)
            .Select(index => 7 + index * 2)
            .ToArray();
        var kids = string.Join(" ", pageObjectIds.Select(id => $"{id} 0 R"));
        objects.Add(Encoding.ASCII.GetBytes($"<< /Type /Pages /Kids [{kids}] /Count {pageContents.Count} >>"));
        objects.Add(Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"));
        objects.Add(Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>"));
        objects.Add(Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Times-Bold >>"));
        objects.Add(Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Times-BoldItalic >>"));

        for (var index = 0; index < pageContents.Count; index++)
        {
            var pageObjectId = pageObjectIds[index];
            var contentObjectId = pageObjectId + 1;
            objects.Add(Encoding.ASCII.GetBytes(
                $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R /F2 4 0 R /F3 5 0 R /F4 6 0 R >> >> /Contents {contentObjectId} 0 R >>"));

            var stream = pageContents[index];
            using var contentObject = new MemoryStream();
            var contentHeader = Encoding.ASCII.GetBytes($"<< /Length {stream.Length} >>\nstream\n");
            contentObject.Write(contentHeader);
            contentObject.Write(stream);
            contentObject.Write(Encoding.ASCII.GetBytes("\nendstream"));
            objects.Add(contentObject.ToArray());
        }

        using var pdf = new MemoryStream();
        pdf.Write(Encoding.ASCII.GetBytes("%PDF-1.4\n"));
        var offsets = new List<long> { 0 };

        for (var index = 0; index < objects.Count; index++)
        {
            offsets.Add(pdf.Position);
            pdf.Write(Encoding.ASCII.GetBytes($"{index + 1} 0 obj\n"));
            pdf.Write(objects[index]);
            pdf.Write(Encoding.ASCII.GetBytes("\nendobj\n"));
        }

        var crossReferenceOffset = pdf.Position;
        pdf.Write(Encoding.ASCII.GetBytes($"xref\n0 {objects.Count + 1}\n"));
        pdf.Write(Encoding.ASCII.GetBytes("0000000000 65535 f \n"));
        foreach (var offset in offsets.Skip(1))
        {
            pdf.Write(Encoding.ASCII.GetBytes($"{offset:0000000000} 00000 n \n"));
        }

        pdf.Write(Encoding.ASCII.GetBytes(
            $"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{crossReferenceOffset}\n%%EOF"));
        return pdf.ToArray();
    }
}
