using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Spectre.Console;
using static ConsoleRenderer;

// Configure the console so headings and symbols display correctly.
Console.OutputEncoding = Encoding.UTF8;
try
{
    var root = new DirectoryInfo(AppContext.BaseDirectory);
    while (root != null && !File.Exists(Path.Combine(root.FullName, "CHG.RAG.slnx"))) root = root.Parent;
    if (root == null) throw new DirectoryNotFoundException("Run from the CHG.RAG solution.");

    // Load Ollama models, document paths, and retrieval settings from appsettings.json.
    var settings = JsonSerializer.Deserialize<Settings>(
        File.ReadAllText(Path.Combine(root.FullName, "CHG.RAG.ConsoleApp", "appsettings.json")))!;

    // Convert document paths to absolute paths relative to the solution root.
    var docs = settings.Documents with
    {
        HandbookPath = Path.GetFullPath(settings.Documents.HandbookPath, root.FullName),
        DemoPolicyPath = Path.GetFullPath(settings.Documents.DemoPolicyPath, root.FullName)
    };
    var r = settings.Retrieval;

    // Validate settings before attempting to read PDFs or call the model.
    if (docs.StartPage < 1 || docs.EndPage > 50 || docs.EndPage < docs.StartPage ||
        r.ChunkOverlap < 0 || r.ChunkSize <= r.ChunkOverlap || r.TopK < 1)
        throw new InvalidDataException("Check pages (1–50), chunk size, overlap and TopK in appsettings.json.");
    
    // Restrict connections to a local HTTP Ollama instance for this demo.
    var uri = new Uri(settings.Ollama.BaseUrl);
    if (!uri.IsLoopback || uri.Scheme != "http") throw new InvalidDataException("Use a local HTTP Ollama endpoint.");
    using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false })
        { BaseAddress = uri, Timeout = TimeSpan.FromMinutes(3) };
    
    // Create the Ollama client and verify both configured models are available.
    var client = new OllamaClient(http, settings.Ollama);
    Header(settings);
    await client.Check();
    AnsiConsole.MarkupLine("[green]✓ Ollama connected · both models available[/]");
    await Run(docs, new DocumentLoader(docs, r), new RagService(client, r), settings);
}
catch (Exception ex)
{
    Error(ex.Message + " Check appsettings.json and start Ollama before launching the demo.");
    Environment.ExitCode = 1;
}

static async Task Run(DocumentOptions docs, DocumentLoader loader, RagService rag, Settings settings)
{
    // Keep each document's search index in memory; the app does not need a database.
    VectorStore? handbook = null, fictional = null;
    string range = $"CHG Member Handbook · pages {docs.StartPage}–{docs.EndPage}";
    // Load a document, split it into chunks, and rebuild its embedding index.
    async Task Refresh(bool policy, bool force)
    {
        var timer = Stopwatch.StartNew();
        var data = policy ? loader.Policy(force ? null : fictional?.Hash) : loader.Handbook();
        if (data == null) return;
        bool changed = policy && fictional != null && fictional.Hash != data.Hash;
        if (changed) AnsiConsole.MarkupLine("[yellow]Document change detected[/]");
        AnsiConsole.WriteLine(policy ? docs.DemoPolicyPath : $"{Path.GetFileName(docs.HandbookPath)} · {data.Pages} pages processed");
        var store = await AnsiConsole.Status().StartAsync("Embedding chunks…", status =>
            rag.Index(data, n => status.Status($"Embedded {n}/{data.Chunks.Count} chunks")));
        if (policy) fictional = store; else handbook = store;
        AnsiConsole.MarkupLine($"[green]✓ Index ready[/] · {data.Chunks.Count} chunks · {store.Dimensions} dimensions · {timer.Elapsed.TotalSeconds:F2}s");
        if (changed) AnsiConsole.MarkupLine("[green]✓ Previous vectors replaced · knowledge base updated · no retraining[/]");
    }

    // Index the handbook and fictional policy once when the console starts.
    foreach (bool policy in new[] { false, true })
    {
        try { await Refresh(policy, true); }
        catch (Exception ex) { Error(ex.Message + " Fix this document and use /reload."); }
    }

    // Show the main menu until the user chooses to exit.
    while (true)
    {
        Stage("COLLECTION");
        AnsiConsole.WriteLine($"1  {range}\n2  Fictional Policy Demo\n3  Auto Demo\n4  Exit");
        Console.Write("> ");
        var choice = Console.ReadLine()?.Trim();
        if (choice is null or "4" or "/exit") return;
        // Option 3 runs the guided, step-by-step RAG demonstration.
        if (choice == "3")
        {
            try
            {
                if (handbook == null) await Refresh(false, true);
                await AutoDemo.Run(handbook!, rag, settings);
            }
            catch (Exception ex) { Error(ex.Message + " Check the handbook and Ollama, then retry."); }
            continue;
        }
        if (choice is not ("1" or "2")) continue;
        bool policy = choice == "2";
        Stage(policy ? "FICTIONAL POLICY · NOT CHG POLICY" : range);
        if (policy) AnsiConsole.WriteLine($"Edit {docs.DemoPolicyPath} and use /repeat.");
        Help(policy);
        string? previous = null;
        SearchResult[] hits = [];
        // Stay in the selected document until /menu returns to the main menu.
        while (true)
        {
            Console.Write("\nQuestion > ");
            var input = Console.ReadLine()?.Trim();
            if (input == null || input == "/exit") return;
            if (input == "/menu") break;
            if (input.Length == 0) continue;
            if (input == "/help") { Help(policy); continue; }
            if (input == "/sources") { Sources(hits, true); continue; }
            try
            {
                if (input == "/reload") { hits = []; await Refresh(policy, true); continue; }
                if (input == "/repeat")
                {
                    if (previous == null) { Error("Ask a question first."); continue; }
                    input = previous;
                    AnsiConsole.WriteLine(input);
                }
                else if (input.StartsWith('/')) { Error("Unknown command. Use /help."); continue; }
                previous = input;
                hits = [];

                // For the fictional policy, reload first if the file changed on disk.
                if (policy) await Refresh(true, false);
                var index = (policy ? fictional : handbook) ?? throw new InvalidOperationException("No index. Use /reload.");
                // Baseline: ask the chat model without supplying handbook passages.
                Stage("WITHOUT RAG · MODEL KNOWLEDGE", "yellow");
                var timer = Stopwatch.StartNew();
                var baseline = await AnsiConsole.Status().StartAsync("Generating from model knowledge…", _ => rag.Baseline(input));
                AnsiConsole.WriteLine(baseline);
                AnsiConsole.MarkupLine($"[grey]{timer.Elapsed.TotalSeconds:F2}s[/]");
                // Retrieval: embed the question and rank the closest document chunks.
                Stage("RETRIEVAL");
                timer.Restart();
                hits = await rag.Retrieve(index, input);
                Sources(hits);
                // Augmented generation: send the question and retrieved passages to the model.
                Stage("WITH RAG", "green");
                var answer = await AnsiConsole.Status().StartAsync("Reading retrieved passages…", _ => rag.Grounded(input, hits));
                AnsiConsole.WriteLine(answer.Text);
                foreach (var c in answer.Sources) AnsiConsole.WriteLine($"[{c.Id}] {c.Source}");
                AnsiConsole.MarkupLine($"[grey]Retrieval + generation · {timer.Elapsed.TotalSeconds:F2}s[/]");
            }
            catch (Exception ex) { Error(ex.Message + " Check the source and Ollama, then retry."); }
        }
    }
}
