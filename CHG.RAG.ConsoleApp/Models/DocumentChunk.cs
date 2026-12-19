record Settings(OllamaOptions Ollama, DocumentOptions Documents, RetrievalOptions Retrieval);
record OllamaOptions(string BaseUrl, string ChatModel, string EmbeddingModel, double Temperature);
record DocumentOptions(string HandbookPath, int StartPage, int EndPage, string DemoPolicyPath);
record RetrievalOptions(int ChunkSize, int ChunkOverlap, int TopK);

record DocumentChunk(string Id, string FileName, int? Page, string Section, string Text)
{
    public string Source => Page is null ? $"{FileName} · {Section}" : $"{FileName} · p. {Page} · {Section}";
}
