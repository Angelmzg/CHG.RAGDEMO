# CHG Member Handbook Assistant

Compare general model knowledge with a response grounded in a local PDF. **Public or synthetic information only. Never enter patient or member details.** Both answers can contain mistakes. Check claims against the cited passages.

## Run on Windows

Install a .NET SDK supporting .NET 10, the .NET 10 runtime and [Ollama for Windows](https://ollama.com/download/windows). Start Ollama and run from the solution directory.

```powershell
ollama pull qwen3:8b
ollama pull embeddinggemma
dotnet run --project CHG.RAG.ConsoleApp
```

Alternatively open `CHG.RAG.slnx` in Visual Studio and start the console project with Ctrl+F5. Initial setup downloads packages and model weights. The app calls local Ollama and keeps the index and conversation in memory. It writes no chat history. Terminal scrollback and Ollama logging are separate.

## Auto Demo

Select **3 — Auto Demo**. Press **Enter** at each prompt or type `/menu` to leave early. The walkthrough reuses the startup index and runs two live questions about routine appointments (page 37) and urgent prior authorization (page 44). Compare each baseline with the cited answer, inspect the question vector and ranked passages, and check the evidence. The demo returns to the menu when finished. Select **4** to exit.

## Five-minute walkthrough

1. **0:00–1:00** Show the indexing statistics. Select **1** and explain that the evidence is limited to physical pages 1–50 of `PDF Files/MemberHandbook.pdf`.
2. **1:00–2:00** Ask a question below. Compare both answers. Even when the baseline happens to be right, ask how the audience could verify it.
3. **2:00–3:00** Type `/sources`. Match the cited ID to the passage and open the PDF at that page. Ask “What is the population of Mars?” to demonstrate abstention.
4. **3:00–4:00** Enter `/menu`, select **2** and ask “What is the turnaround time for a Blue Star request?” Open `Documents/DemoPolicy.txt` and change **72 hours** to **24 hours**. Save the file.
5. **4:00–5:00** Type `/repeat`. Show the replacement of the fictional policy vectors and the new answer. Restore **72 hours** and save for the next presentation. Use `/exit` to quit.

Use `/help` for sample questions and `/reload` to rebuild the selected index. Switching collections clears the last question and source history.

## Questions from the supplied edition

| Question | PDF page | Evidence to look for |
| --- | ---: | --- |
| How soon must a new Medi-Cal-only member choose a PCP? | 26 | Within 30 days. CHG chooses one if the member does not. |
| How long is the wait for a routine primary care appointment? | 37 | The timely access table gives 10 business days. |
| How much notice do most providers require to cancel an appointment? | 40 | 24 hours (one business day). |
| How long does CHG have to decide a standard prior authorization after receiving the necessary information? | 43 | Five business days from receipt of the information reasonably needed to decide. |
| What is the urgent prior authorization decision deadline if delay could seriously endanger my health? | 43–44 | When CHG finds the standard timeframe poses the specified risk following a provider request, the decision limit is 72 hours. Distinguish decisions from appointment wait times. |

## How it works

- PdfPig reads each selected page separately. The loader retains chapter headings and removes repeated contact footers. Chunks stay on one page, target 350 words and overlap by 60 words when a page needs splitting.
- EmbeddingGemma embeds batches of eight chunks via `/api/embed`. Each collection has its own in-memory vectors. C# cosine similarity ranks the closest three chunks, or fewer if the collection is smaller. Scores measure proximity, not probability of correctness.
- Two independent requests to `/api/chat` use Qwen3 with thinking disabled. Only the second receives evidence. The app maps bracketed IDs to retrieved chunks and withholds responses with missing or unknown IDs. Verify the claims manually with `/sources`.
- A SHA-256 hash check before each fictional question triggers reindexing on edits. The handbook remains unchanged. Restarting rebuilds both indexes.

## Troubleshooting

- **Connection refused** — Launch Ollama or run `ollama serve` in another terminal. Check `ollama list` for both models and rerun the pull commands if needed.
- **Missing source** — Check the solution-relative paths in `CHG.RAG.ConsoleApp/appsettings.json`. Restore the file and run `/reload`. The PDF needs a readable text layer. Keep the configured range within pages 1–50.
- **Slow first answer** — Allow time for model loading. Run `ollama ps` to inspect memory and GPU usage. Warm both models with a question before presenting.
- **No supported answer** — Read `/sources`, confirm the selected collection and try a more specific question. The examples assume the full 1–50 range. Restart after changing settings.
