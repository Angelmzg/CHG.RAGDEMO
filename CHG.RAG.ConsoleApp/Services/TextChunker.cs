static class TextChunker
{
    // Each call is confined to a single physical page or the fictional text file.
    public static IEnumerable<string> Split(string text, RetrievalOptions options)
    {
        var words = new List<string>();
        var breaks = new HashSet<int>();
        foreach (var line in text.Split('\n'))
        {
            words.AddRange(line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
            if (string.IsNullOrWhiteSpace(line) || line.TrimEnd().EndsWith('.'))
                breaks.Add(words.Count);
        }
        int start = 0;
        while (start < words.Count)
        {
            int end = Math.Min(start + options.ChunkSize, words.Count);
            if (end < words.Count)
            {
                int minimum = start + Math.Max(options.ChunkOverlap + 1, options.ChunkSize * 4 / 5);
                int paragraph = breaks.Where(i => i >= minimum && i <= end).DefaultIfEmpty().Max();
                if (paragraph > 0) end = paragraph;
                else
                    for (int i = end; i >= minimum; i--)
                        if (words[i - 1].EndsWith('.')) { end = i; break; }
            }
            yield return string.Join(" ", words.GetRange(start, end - start));
            if (end == words.Count) yield break;
            start = end - options.ChunkOverlap;
        }
    }
}
