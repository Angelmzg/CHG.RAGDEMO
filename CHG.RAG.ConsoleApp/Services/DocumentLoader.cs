using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using System.Security.Cryptography;
using System.Text;

record DocumentData(List<DocumentChunk> Chunks, int Pages, string? Hash);

class DocumentLoader(DocumentOptions paths, RetrievalOptions options)
{
    public DocumentData Handbook()
    {
        using var pdf = PdfDocument.Open(paths.HandbookPath);
        int last = Math.Min(Math.Min(50, paths.EndPage), pdf.NumberOfPages);
        var chunks = new List<DocumentChunk>();
        for (int page = paths.StartPage; page <= last; page++)
        {
            var lines = ContentOrderTextExtractor.GetText(pdf.GetPage(page))
                .Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length == 0) continue;
            // The supplied PDF puts the repeated contact footer immediately after the chapter header.
            int footer = Array.FindIndex(lines, line => line.StartsWith("Or call the California Relay Line"));
            string body = string.Join("\n", lines.Skip(footer is > 0 and <= 5 ? footer + 1 : 0));
            foreach (var text in TextChunker.Split(body, options))
                chunks.Add(new($"H{chunks.Count + 1}", Path.GetFileName(paths.HandbookPath), page, lines[0], text));
        }
        return new(chunks, last - paths.StartPage + 1, null);
    }

    public DocumentData? Policy(string? previousHash)
    {
        string body = File.ReadAllText(paths.DemoPolicyPath);
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(body)));
        if (hash == previousHash) return null;
        string section = body.Split('\n').FirstOrDefault(x => x.StartsWith("Section "))?.Trim() ?? "Fictional policy";
        var chunks = TextChunker.Split(body, options).Select((text, i) =>
            new DocumentChunk($"P{i + 1}", Path.GetFileName(paths.DemoPolicyPath), null, section, text)).ToList();
        return new(chunks, 0, hash);
    }
}
