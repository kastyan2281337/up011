using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace Admissions.Infrastructure.Ocr;

/// <summary>
/// Pure .NET PDF text-layer extractor supporting FlateDecode streams, literal/hex strings, UTF-16BE and ToUnicode CMaps.
/// </summary>
public static partial class PdfTextExtractor
{
    public static string ExtractText(string filePath)
    {
        var bytes = File.ReadAllBytes(filePath);
        return ExtractTextFromBytes(bytes);
    }

    public static string ExtractTextFromBytes(byte[] pdfBytes)
    {
        var latin1 = Encoding.Latin1.GetString(pdfBytes);
        var cMap = new Dictionary<int, string>();
        var textStreams = new List<string>();

        var streamMatches = StreamRegex().Matches(latin1);
        foreach (Match match in streamMatches)
        {
            var dictHeader = match.Groups["dict"].Value;
            var rawStart = match.Groups["data"].Index;
            var rawLength = match.Groups["data"].Length;
            if (rawLength <= 0 || rawStart + rawLength > pdfBytes.Length)
                continue;

            var streamBytes = new byte[rawLength];
            Buffer.BlockCopy(pdfBytes, rawStart, streamBytes, 0, rawLength);

            var decodedBytes = dictHeader.Contains("/FlateDecode", StringComparison.OrdinalIgnoreCase)
                ? TryDecompressFlate(streamBytes)
                : streamBytes;

            if (decodedBytes == null || decodedBytes.Length == 0)
                continue;

            var content = Encoding.Latin1.GetString(decodedBytes);

            if (content.Contains("beginbfchar", StringComparison.Ordinal) ||
                content.Contains("beginbfrange", StringComparison.Ordinal))
            {
                ParseCMap(content, cMap);
                continue;
            }

            if (content.Contains("BT", StringComparison.Ordinal) &&
                (content.Contains("Tj", StringComparison.Ordinal) || content.Contains("TJ", StringComparison.Ordinal)))
            {
                textStreams.Add(content);
            }
        }

        if (textStreams.Count == 0 && latin1.Contains("BT", StringComparison.Ordinal))
        {
            textStreams.Add(latin1);
        }

        var sb = new StringBuilder();
        foreach (var streamContent in textStreams)
        {
            ExtractFromContentStream(streamContent, cMap, sb);
        }

        return Regex.Replace(sb.ToString(), @"[ \t]+", " ")
            .Replace("\r\n", "\n")
            .Trim();
    }

    private static byte[]? TryDecompressFlate(byte[] compressed)
    {
        try
        {
            using var input = new MemoryStream(compressed);
            using var zlib = new ZLibStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            zlib.CopyTo(output);
            return output.ToArray();
        }
        catch
        {
            try
            {
                using var input = new MemoryStream(compressed);
                using var deflate = new DeflateStream(input, CompressionMode.Decompress);
                using var output = new MemoryStream();
                deflate.CopyTo(output);
                return output.ToArray();
            }
            catch
            {
                return null;
            }
        }
    }

    private static void ParseCMap(string cmapText, Dictionary<int, string> map)
    {
        foreach (Match m in BfCharRegex().Matches(cmapText))
        {
            var block = m.Groups[1].Value;
            foreach (Match line in HexPairRegex().Matches(block))
            {
                if (int.TryParse(line.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var src))
                {
                    map[src] = DecodeHexUnicode(line.Groups[2].Value);
                }
            }
        }

        foreach (Match m in BfRangeRegex().Matches(cmapText))
        {
            var block = m.Groups[1].Value;
            foreach (Match line in BfRangeLineRegex().Matches(block))
            {
                if (int.TryParse(line.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var start) &&
                    int.TryParse(line.Groups[2].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var end))
                {
                    var targetHex = line.Groups[3].Value;
                    if (int.TryParse(targetHex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var dstStart))
                    {
                        for (var code = start; code <= end && code - start < 512; code++)
                        {
                            map[code] = char.ConvertFromUtf32(dstStart + (code - start));
                        }
                    }
                }
            }
        }
    }

    private static void ExtractFromContentStream(string content, Dictionary<int, string> cMap, StringBuilder sb)
    {
        foreach (Match btBlock in BtEtRegex().Matches(content))
        {
            var block = btBlock.Value;
            var tokens = PdfTextOpRegex().Matches(block);
            foreach (Match op in tokens)
            {
                if (op.Groups["lit"].Success)
                {
                    sb.Append(DecodeLiteralString(op.Groups["lit"].Value));
                }
                else if (op.Groups["hex"].Success)
                {
                    sb.Append(DecodeHexText(op.Groups["hex"].Value, cMap));
                }
                else if (op.Groups["arr"].Success)
                {
                    foreach (Match inner in PdfArrayItemRegex().Matches(op.Groups["arr"].Value))
                    {
                        if (inner.Groups["lit"].Success)
                            sb.Append(DecodeLiteralString(inner.Groups["lit"].Value));
                        else if (inner.Groups["hex"].Success)
                            sb.Append(DecodeHexText(inner.Groups["hex"].Value, cMap));
                    }
                }

                if (op.Value.EndsWith("'", StringComparison.Ordinal) ||
                    op.Value.EndsWith("\"", StringComparison.Ordinal) ||
                    op.Value.EndsWith("T*", StringComparison.Ordinal))
                {
                    sb.AppendLine();
                }
            }

            if (block.Contains("Td", StringComparison.Ordinal) ||
                block.Contains("TD", StringComparison.Ordinal) ||
                block.Contains("Tm", StringComparison.Ordinal))
            {
                sb.AppendLine();
            }
        }
    }

    private static string DecodeLiteralString(string raw)
    {
        var bytes = new List<byte>(raw.Length);
        for (var i = 0; i < raw.Length; i++)
        {
            var ch = raw[i];
            if (ch == '\\' && i + 1 < raw.Length)
            {
                var next = raw[++i];
                switch (next)
                {
                    case 'n': bytes.Add((byte)'\n'); break;
                    case 'r': bytes.Add((byte)'\r'); break;
                    case 't': bytes.Add((byte)'\t'); break;
                    case 'b': bytes.Add((byte)'\b'); break;
                    case 'f': bytes.Add((byte)'\f'); break;
                    case '\\': bytes.Add((byte)'\\'); break;
                    case '(': bytes.Add((byte)'('); break;
                    case ')': bytes.Add((byte)')'); break;
                    default:
                        if (next is >= '0' and <= '7')
                        {
                            var oct = new StringBuilder();
                            oct.Append(next);
                            for (var j = 0; j < 2 && i + 1 < raw.Length && raw[i + 1] is >= '0' and <= '7'; j++)
                                oct.Append(raw[++i]);
                            bytes.Add((byte)Convert.ToInt32(oct.ToString(), 8));
                        }
                        else
                        {
                            bytes.Add((byte)next);
                        }
                        break;
                }
            }
            else
            {
                bytes.Add((byte)ch);
            }
        }

        var arr = bytes.ToArray();
        if (arr.Length >= 2 && arr[0] == 0xFE && arr[1] == 0xFF)
            return Encoding.BigEndianUnicode.GetString(arr, 2, arr.Length - 2);

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var hasHighBytes = arr.Any(b => b >= 0x80);
        return hasHighBytes
            ? Encoding.GetEncoding(1251).GetString(arr)
            : Encoding.UTF8.GetString(arr);
    }

    private static string DecodeHexText(string hex, Dictionary<int, string> cMap)
    {
        var clean = Regex.Replace(hex, @"\s+", "");
        if (clean.Length % 2 != 0) clean += "0";

        if (clean.StartsWith("FEFF", StringComparison.OrdinalIgnoreCase))
            return DecodeHexUnicode(clean[4..]);

        var sb = new StringBuilder();
        if (cMap.Count > 0 && clean.Length >= 4)
        {
            var matched4 = true;
            for (var i = 0; i + 3 < clean.Length; i += 4)
            {
                if (int.TryParse(clean.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code) &&
                    cMap.TryGetValue(code, out var mapped))
                {
                    sb.Append(mapped);
                }
                else
                {
                    matched4 = false;
                    break;
                }
            }
            if (matched4 && sb.Length > 0)
                return sb.ToString();
            sb.Clear();
        }

        var rawBytes = new byte[clean.Length / 2];
        for (var i = 0; i < rawBytes.Length; i++)
        {
            rawBytes[i] = byte.Parse(clean.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            if (cMap.TryGetValue(rawBytes[i], out var mappedByte))
                sb.Append(mappedByte);
        }

        if (sb.Length == rawBytes.Length)
            return sb.ToString();

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return rawBytes.Any(b => b >= 0x80)
            ? Encoding.GetEncoding(1251).GetString(rawBytes)
            : Encoding.UTF8.GetString(rawBytes);
    }

    private static string DecodeHexUnicode(string hex)
    {
        var clean = Regex.Replace(hex, @"\s+", "");
        var sb = new StringBuilder();
        for (var i = 0; i + 3 < clean.Length; i += 4)
        {
            if (int.TryParse(clean.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var cp))
                sb.Append(char.ConvertFromUtf32(cp));
        }
        return sb.ToString();
    }

    [GeneratedRegex(@"<<(?<dict>.*?)>>\s*stream\r?\n(?<data>.*?)\r?\n?endstream", RegexOptions.Singleline)]
    private static partial Regex StreamRegex();

    [GeneratedRegex(@"beginbfchar(.*?)endbfchar", RegexOptions.Singleline)]
    private static partial Regex BfCharRegex();

    [GeneratedRegex(@"beginbfrange(.*?)endbfrange", RegexOptions.Singleline)]
    private static partial Regex BfRangeRegex();

    [GeneratedRegex(@"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>")]
    private static partial Regex HexPairRegex();

    [GeneratedRegex(@"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>")]
    private static partial Regex BfRangeLineRegex();

    [GeneratedRegex(@"BT\s+(.*?)\s+ET", RegexOptions.Singleline)]
    private static partial Regex BtEtRegex();

    [GeneratedRegex(@"\((?<lit>(?:\\.|[^\\()])*)\)\s*(?:Tj|'|\"")|<(?<hex>[0-9A-Fa-f\s]+)>\s*Tj|\[(?<arr>[^\]]*)\]\s*TJ|T\*", RegexOptions.Singleline)]
    private static partial Regex PdfTextOpRegex();

    [GeneratedRegex(@"\((?<lit>(?:\\.|[^\\()])*)\)|<(?<hex>[0-9A-Fa-f\s]+)>")]
    private static partial Regex PdfArrayItemRegex();
}
