using Spectre.Console;
using static ConsoleRenderer;

static class AutoDemo
{
    public const string Appointment = "How long is the wait for a routine primary care appointment?";
    public const string Authorization = "What is the urgent prior authorization decision deadline if delay could seriously endanger my health?";

    static bool Next(string action)
    {
        while (true)
        {
            AnsiConsole.Markup($"\n[bold aqua]Press ENTER[/] to {action}  [grey]·  /menu to stop[/]  ");
            var input = Console.ReadLine()?.Trim();
            AnsiConsole.WriteLine();
            if (input is null or "/menu") return false;
            if (input == "") return true;
        }
    }

    // Walk through retrieval and generation one stage at a time.
    public static async Task Run(VectorStore index, RagService rag, Settings settings)
    {
        Stage("AUTO DEMO · PREPARING THE HANDBOOK");
        var sample = index.FirstOnPage(37);
        if (sample == null || index.FirstOnPage(44) == null)
        {
            Error("Auto Demo needs handbook pages 37 and 44. Check the PDF and configured page range.");
            return;
        }
        var options = settings.Retrieval;
        var models = settings.Ollama;
        AnsiConsole.WriteLine($"At startup, the app split {index.Pages} PDF pages into {index.Count} passages called chunks.");
        AnsiConsole.WriteLine($"Each stays on one page, with up to {options.ChunkSize} words and {options.ChunkOverlap} words of overlap when split.");
        AnsiConsole.WriteLine($"[{sample.Id}] {sample.Source}\n{sample.Text[..Math.Min(160, sample.Text.Length)]}…");
        if (!Next("see how the index works")) return;

        Stage("AUTO DEMO · DOCUMENT EMBEDDINGS");
        AnsiConsole.WriteLine($"{models.EmbeddingModel} converted each chunk into a list of {index.Dimensions} numbers called an embedding.");
        AnsiConsole.WriteLine($"We will reuse these {index.Count} vectors in memory for two questions. The fictional policy is excluded.");

        var examples = new[] { (Appointment, "routine) primary care"), (Authorization, "decision in no longer") };
        int number = 0;
        foreach (var (question, phrase) in examples)
        {
            number++;
            if (!Next($"start question {number} of {examples.Length}")) return;
            Stage($"QUESTION {number} OF {examples.Length}");
            AnsiConsole.WriteLine(question);
            // Stage 1 demonstrates a baseline answer with no retrieved handbook context.
            if (!Next("ask without the handbook")) return;
            Stage("1 / 5 · WITHOUT RAG", "yellow");
            AnsiConsole.WriteLine($"Sending the question alone to {models.ChatModel}. Look for a specific deadline and its source.");
            AnsiConsole.WriteLine(await AnsiConsole.Status().StartAsync("Generating a baseline…", _ => rag.Baseline(question)));

            // Stage 2 converts the question into an embedding for semantic comparison.
            if (!Next("embed the question")) return;
            Stage("2 / 5 · QUESTION EMBEDDING");
            AnsiConsole.WriteLine($"Using the same embedding model as the handbook so we can compare meaning.");
            var vector = await rag.EmbedQuestion(question);
            AnsiConsole.WriteLine($"First six of {vector.Length} values: {string.Join(", ", vector.Take(6).Select(n => n.ToString("F4")))} …");

            // Stage 3 compares the question vector with every stored chunk.
            if (!Next("rank the handbook passages")) return;
            Stage("3 / 5 · RETRIEVAL");
            var hits = index.Search(vector, options.TopK);
            AnsiConsole.WriteLine($"Comparing the question with all {index.Count} chunks using cosine similarity. Showing the closest {hits.Length}.");
            AnsiConsole.WriteLine("Higher scores indicate a closer match. They do not measure answer accuracy.");
            Sources(hits);

            // Stage 4 builds the prompt by combining the question with source passages.
            if (!Next("build the prompt")) return;
            Stage("4 / 5 · AUGMENTATION");
            AnsiConsole.WriteLine($"Question: {question}");
            AnsiConsole.WriteLine("Full passages included: " + string.Join(", ", hits.Select(h => $"[{h.Chunk.Id}] p. {h.Chunk.Page}")));
            AnsiConsole.WriteLine("Instructions: Use only these passages. Cite each factual answer. Say you don't know if the evidence is missing.");

            // Stage 5 generates a grounded answer and validates the displayed citations.
            if (!Next("generate and check the cited answer")) return;
            Stage("5 / 5 · WITH RAG", "green");
            var answer = await AnsiConsole.Status().StartAsync($"Asking {models.ChatModel} with context…", _ => rag.Grounded(question, hits));
            AnsiConsole.WriteLine(answer.Text);
            if (answer.Sources.Length == 0) continue;
            AnsiConsole.MarkupLine("\n[bold]Check the answer against the cited text[/]");
            foreach (var source in answer.Sources)
            {
                int match = source.Text.IndexOf(phrase, StringComparison.OrdinalIgnoreCase);
                int start = Math.Max(0, match - 110);
                int end = Math.Min(source.Text.Length, start + 300);
                AnsiConsole.WriteLine($"[{source.Id}] {source.Source}");
                AnsiConsole.WriteLine((start > 0 ? "…" : "") + source.Text[start..end] + (end < source.Text.Length ? "…" : ""));
            }
        }
        Stage("AUTO DEMO COMPLETE", "green");
        AnsiConsole.WriteLine("Both runs used the same local model. Retrieval supplied different handbook passages for each question without retraining.");
        Next("return to the menu");
    }
}
