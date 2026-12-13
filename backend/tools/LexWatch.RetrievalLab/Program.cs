using System.Text.Json;

namespace LexWatch.RetrievalLab;

internal static class EntryPoint
{
    public static async Task Main(string[] args)
    {
        // This executable has no database or network transport. --bootstrap skips only the
        // corpus approval check for the initial, explicitly reviewed fixture generation;
        // it never updates the source manifest and still verifies all source files.
        var root = Directory.GetCurrentDirectory();
        if (args.Length < 2 || args[0] != "--output" || args.Skip(2).Any(a => a != "--bootstrap"))
            throw new ArgumentException("Run from repository root: --output <path> [--bootstrap]");
        var manifest = JsonSerializer.Deserialize<SourceManifest>(File.ReadAllText(Path.Combine(root, "fixtures/retrieval-lab/sources.json")), CorpusExporter.Json)!;
        manifest.VerifyInputs(root);
        var bytes = CorpusExporter.Serialize(await CorpusExporter.ExportAsync(root));
        if (!args.Contains("--bootstrap")) manifest.VerifyCorpus(bytes);
        var output = Path.GetFullPath(args[1]);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        var temp = output + ".tmp";
        try { await File.WriteAllBytesAsync(temp, bytes); File.Move(temp, output, true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
        Console.WriteLine($"Exported pinned corpus ({bytes.Length} bytes); SHA256 {CorpusExporter.Digest(bytes)}");
    }
}
