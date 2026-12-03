using System.Globalization;
using System.Text;

namespace Fairtax.Services;

public sealed class ReceiptPdfService
{
    public byte[] Generate(Order order)
    {
        ArgumentNullException.ThrowIfNull(order);

        var receiptLines = BuildReceiptLines(order);
        var pages = receiptLines
            .Chunk(46)
            .Select(lines => BuildPageContent(lines))
            .ToList();

        return BuildPdf(pages);
    }

    private static List<string> BuildReceiptLines(Order order)
    {
        var lines = new List<string>
        {
            "FAIRTAX FARMERS MART",
            "ORDER RECEIPT",
            "",
            $"Order number: {order.Id}",
            $"Date: {order.CreatedAt.ToLocalTime().ToString("dd MMM yyyy hh:mm tt", CultureInfo.InvariantCulture)}",
            $"Order status: {order.StatusText}",
            "",
            "CUSTOMER",
            $"Name: {order.CustomerName}",
            $"Email: {order.Email}",
            $"Phone: {order.Phone}",
            "",
            "FULFILLMENT",
            $"Method: {order.DeliveryMethod}",
            $"Items: {order.ItemCount}"
        };

        if (!string.IsNullOrWhiteSpace(order.Address))
        {
            lines.Add($"Address: {order.Address}");
        }

        if (!string.IsNullOrWhiteSpace(order.Municipality))
        {
            lines.Add($"Municipality: {order.Municipality}");
        }

        lines.Add($"PAYMENT: {order.PaymentMethod}");
        lines.Add(order.PaymentMethod switch
        {
            "Cash on Delivery" => "Payment status: Due upon delivery",
            "GCash" or "Maya" or "Bank Transfer" => "Payment status: Awaiting payment verification",
            _ => "Payment status: Pending"
        });

        if (order.PaymentMethod is "GCash" or "Maya" or "Bank Transfer")
        {
            lines.Add("Demo checkout only: no payment was processed or collected.");
            lines.Add("Use only payment instructions verified by Fairtax.");
        }

        lines.Add("");
        lines.Add("ORDER ITEMS");
        lines.Add("-----------------------------------------------");

        foreach (var item in order.Lines)
        {
            lines.Add($"{item.Quantity} x {item.Name} @ PHP {item.Price:N2} / {item.Unit} = PHP {item.LineTotal:N2}");
        }

        lines.Add("-----------------------------------------------");
        lines.Add($"Subtotal: PHP {order.Subtotal:N2}");
        lines.Add($"Delivery fee: PHP {order.DeliveryFee:N2}");
        lines.Add($"TOTAL: PHP {order.Total:N2}");

        if (!string.IsNullOrWhiteSpace(order.Notes))
        {
            lines.Add("");
            lines.Add($"Delivery notes: {order.Notes}");
        }

        lines.Add("");
        lines.Add("Thank you for supporting local farmers and producers.");
        lines.Add("Fairtax Farmers Mart - Rooted in Aklan, Philippines");

        return lines.SelectMany(WrapLine).ToList();
    }

    private static IEnumerable<string> WrapLine(string value)
    {
        const int maxLength = 88;
        var remaining = ToPdfText(value);

        if (remaining.Length == 0)
        {
            yield return "";
            yield break;
        }

        while (remaining.Length > maxLength)
        {
            var breakAt = remaining.LastIndexOf(' ', maxLength);
            if (breakAt <= 0)
            {
                breakAt = maxLength;
            }

            yield return remaining[..breakAt];
            remaining = remaining[breakAt..].TrimStart();
        }

        yield return remaining;
    }

    private static string ToPdfText(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            builder.Append(character is >= ' ' and <= '~' ? character : '?');
        }

        return builder.ToString();
    }

    private static byte[] BuildPageContent(IEnumerable<string> lines)
    {
        var content = new StringBuilder();
        content.AppendLine("BT");
        content.AppendLine("/F1 10 Tf");
        content.AppendLine("50 760 Td");

        var firstLine = true;
        foreach (var line in lines)
        {
            if (!firstLine)
            {
                content.AppendLine("0 -15 Td");
            }

            content.Append('(')
                .Append(EscapePdfString(line))
                .AppendLine(") Tj");
            firstLine = false;
        }

        content.AppendLine("ET");
        return Encoding.ASCII.GetBytes(content.ToString());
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
            .Select(index => 4 + index * 2)
            .ToArray();
        var kids = string.Join(" ", pageObjectIds.Select(id => $"{id} 0 R"));
        objects.Add(Encoding.ASCII.GetBytes($"<< /Type /Pages /Kids [{kids}] /Count {pageContents.Count} >>"));
        objects.Add(Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"));

        for (var index = 0; index < pageContents.Count; index++)
        {
            var pageObjectId = pageObjectIds[index];
            var contentObjectId = pageObjectId + 1;
            objects.Add(Encoding.ASCII.GetBytes(
                $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 3 0 R >> >> /Contents {contentObjectId} 0 R >>"));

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
