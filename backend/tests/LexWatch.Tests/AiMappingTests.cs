using LexWatch.Api.Ai;
using System.Text.Json;

namespace LexWatch.Tests;

public class AiMappingTests
{
    [Fact]
    public void Ordered_business_projection_matches_literal_python_vectors()
    {
        var vectors = JsonDocument.Parse(File.ReadAllText(Path.Combine(LawFixtures.Dir, "../retrieval/provenance_golden.json")));
        foreach (var vector in vectors.RootElement.GetProperty("fingerprint").EnumerateArray())
        {
            var request = vector.GetProperty("request").Deserialize<AnalyzeRequest>()!;
            Assert.Equal(vector.GetProperty("canonical").GetString(), AnalysisFingerprint.Canonical(request));
            Assert.Equal(vector.GetProperty("sha256").GetString(), AnalysisFingerprint.Compute(request));
        }
    }

    [Fact]
    public void Source_normalization_matches_shared_vectors()
    {
        var vectors = JsonDocument.Parse(File.ReadAllText(Path.Combine(LawFixtures.Dir, "../retrieval/provenance_golden.json")));
        foreach (var vector in vectors.RootElement.GetProperty("normalization").EnumerateArray())
            Assert.Equal(vector.GetProperty("normalized").GetString(), EvidenceContent.Normalize(vector.GetProperty("input").GetString()!));
    }

    [Theory]
    [InlineData(ProviderInfoKind.Nvidia, "nvidia")]
    [InlineData(ProviderInfoKind.Cloudflare, "cloudflare")]
    [InlineData(ProviderInfoKind.Groq, "groq")]
    [InlineData(ProviderInfoKind.Fallback, "fallback")]
    public void Provider_kind_maps_to_stored_value(ProviderInfoKind kind, string stored) =>
        Assert.Equal(stored, AiMapping.ProviderKind(new ProviderInfo { Kind = kind, Name = "x" }));
}
