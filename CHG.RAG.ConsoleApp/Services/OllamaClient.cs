using System.Net.Http.Json;
using System.Text.Json;

class OllamaClient(HttpClient http, OllamaOptions options)
{
    public async Task Check()
    {
        var tags = await http.GetFromJsonAsync<JsonElement>("api/tags");
        var names = tags.GetProperty("models").EnumerateArray()
            .Select(m => m.GetProperty("name").GetString()).ToArray();
        foreach (string model in new[] { options.ChatModel, options.EmbeddingModel })
            if (!names.Contains(model) && !names.Contains(model + ":latest"))
                throw new InvalidOperationException($"Missing model. Run ollama pull {model}");
    }

    async Task<JsonElement> Post(string route, object request)
    {
        using var response = await http.PostAsJsonAsync(route, request);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        if (json.TryGetProperty("error", out var error)) throw new InvalidOperationException(error.GetString());
        response.EnsureSuccessStatusCode();
        return json;
    }

    public async Task<float[][]> Embed(string[] input)
    {
        var result = await Post("api/embed", new { model = options.EmbeddingModel, input, truncate = false });
        var vectors = result.GetProperty("embeddings").Deserialize<float[][]>();
        if (vectors == null || vectors.Length != input.Length || vectors.Any(v => v.Length == 0))
            throw new InvalidDataException("Ollama returned incomplete embeddings.");
        return vectors;
    }

    public async Task<string> Chat(string system, string question)
    {
        var result = await Post("api/chat", new
        {
            model = options.ChatModel, stream = false, think = false,
            options = new { temperature = options.Temperature, num_ctx = 8192, num_predict = 450 },
            messages = new[] { new { role = "system", content = system }, new { role = "user", content = question } }
        });
        return result.GetProperty("message").GetProperty("content").GetString()?.Trim()
            ?? throw new InvalidDataException("Empty Ollama response.");
    }
}
