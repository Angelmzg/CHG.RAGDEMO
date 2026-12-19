using Spectre.Console;

static class ConsoleRenderer
{
    // Render the demo title, configured models, and privacy warning.
    public static void Header(Settings settings)
    {
        AnsiConsole.Write(new Panel(new Markup("[bold aqua]CHG RAG DEMO[/]   •   Member Handbook AI Assistant"))
            .Border(BoxBorder.Double).BorderColor(Color.Teal).Expand());
        AnsiConsole.WriteLine($"Local generation  {settings.Ollama.ChatModel}    Embeddings  {settings.Ollama.EmbeddingModel}");
        AnsiConsole.MarkupLine("[bold yellow]Public or synthetic data only. Do not enter patient or member information.[/]");
    }

    public static void Stage(string title, string color = "aqua") =>
        AnsiConsole.Write(new Rule($"[bold {color}]{title}[/]").LeftJustified());

    public static void Error(string text) => AnsiConsole.MarkupLine($"[red]{Markup.Escape(text)}[/]");

    // Print retrieved passages with rank, similarity score, source, and text preview.
    public static void Sources(SearchResult[] results, bool full = false)
    {
        if (results.Length == 0) { AnsiConsole.WriteLine("Ask a question first."); return; }
        int rank = 0;
        foreach (var hit in results)
        {
            var c = hit.Chunk;
            AnsiConsole.MarkupLine($"[aqua]{++rank}   cosine {hit.Score:F3}   [[{c.Id}]][/]  {Markup.Escape(c.Source)}");
            AnsiConsole.WriteLine(full || c.Text.Length <= 145 ? c.Text : c.Text[..145] + "…");
        }
    }

    public static void Help(bool policy)
    {
        AnsiConsole.WriteLine("""
            /sources  Read retrieved text    /repeat  Ask again
            /reload   Rebuild this index     /menu    Switch documents
            /help     Show examples          /exit    Quit
            """);
        AnsiConsole.WriteLine(policy ? "What is the turnaround time for a Blue Star request?" : $"""
            p. 26  How soon must a new Medi-Cal-only member choose a PCP?
            p. 37  {AutoDemo.Appointment}
            p. 40  How much notice do most providers require to cancel an appointment?
            p. 43  How long does CHG have to decide a standard prior authorization after receiving the necessary information?
            p. 44  {AutoDemo.Authorization}
            """);
    }
}
