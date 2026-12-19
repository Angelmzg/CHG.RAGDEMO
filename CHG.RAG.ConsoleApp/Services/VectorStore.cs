class VectorStore(DocumentData data, float[][] vectors)
{
    public string? Hash => data.Hash;
    public int Dimensions => vectors[0].Length;
    public int Count => data.Chunks.Count;
    public int Pages => data.Pages;
    public DocumentChunk? FirstOnPage(int page) => data.Chunks.FirstOrDefault(c => c.Page == page);

    public SearchResult[] Search(float[] query, int count) =>
        data.Chunks.Select((chunk, i) => new SearchResult(chunk, Cosine(query, vectors[i])))
            .OrderByDescending(hit => hit.Score).Take(count).ToArray();

    static double Cosine(float[] a, float[] b)
    {
        if (a.Length != b.Length) throw new InvalidDataException("Embedding sizes differ. Use /reload.");
        double dot = 0, left = 0, right = 0;
        for (int i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            left += a[i] * a[i];
            right += b[i] * b[i];
        }
        return left * right == 0 ? 0 : dot / Math.Sqrt(left * right);
    }
}
