using System.Text;
using Admissions.Infrastructure.Ocr;

namespace Admissions.Tests;

[TestClass]
public class PdfTextExtractorTests
{
    [TestMethod]
    public void ExtractTextFromBytes_ReadsUtf16BeCyrillicPdfText()
    {
        var text = "ФИО: Тестов Пётр Сергеевич\nДата рождения: 10.05.2009\nСерия 65 24 Номер 112233";
        var pdfBytes = BuildMinimalUtf16Pdf(text.Split('\n'));

        var extracted = PdfTextExtractor.ExtractTextFromBytes(pdfBytes);

        Assert.IsTrue(extracted.Contains("Тестов"));
        Assert.IsTrue(extracted.Contains("10.05.2009"));
        Assert.IsTrue(extracted.Contains("65 24"));
    }

    private static byte[] BuildMinimalUtf16Pdf(string[] lines)
    {
        var sbContent = new StringBuilder();
        sbContent.AppendLine("BT");
        sbContent.AppendLine("/F1 12 Tf");
        foreach (var line in lines)
        {
            var utf16 = Encoding.BigEndianUnicode.GetBytes(line);
            var hex = "FEFF" + Convert.ToHexString(utf16);
            sbContent.AppendLine($"<{hex}> Tj T*");
        }
        sbContent.AppendLine("ET");

        var contentStr = sbContent.ToString();
        var pdf = $"%PDF-1.4\n1 0 obj\n<< /Length {contentStr.Length} >>\nstream\n{contentStr}\nendstream\nendobj\n%%EOF";
        return Encoding.Latin1.GetBytes(pdf);
    }
}
