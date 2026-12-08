using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.WebUtilities;
using EvidenceRow = LexWatch.Api.Data.Entities.Evidence;

namespace LexWatch.Api.Ai;

public sealed class EvidenceHold(string reason) : Exception(reason);

/// <summary>A stored citation keeps its original row and may select a separately acquired source for review.</summary>
public static partial class EvidenceContent
{
    public const int PassageLimit = 4000;

    public static string Digest(string text) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(text))));

    public static string Normalize(string text) => string.Join('\n', text.Normalize().Replace("\r\n", "\n").Replace('\r', '\n')
        .Split('\n').Select(line => line.TrimEnd()));

    [GeneratedRegex(@"^(?:제)?(\d+)(?:조(?:의(?<branch>\d+))?|의(?<branch>\d+)조?)?$")]
    private static partial Regex ArticleNumber();

    public static string Key(string id)
    {
        var fields = id.Split(':', 3);
        if (fields.Length != 3 || fields[0] is not ("law" or "oldnew")) return id;
        var m = ArticleNumber().Match(fields[2].Trim());
        return m.Success ? $"{fields[0]}:{fields[1]}:제{m.Groups[1].Value}조" +
            (m.Groups["branch"].Success ? "의" + m.Groups["branch"].Value : "") : id;
    }

    public static Evidence Read(EvidenceRow row)
    {
        if (row.ProvenanceJson is null)
            return new Evidence { Id = row.EvidenceId, Kind = row.Kind, Title = row.Title, Body = row.Body,
                Source_url = PublicViewerUrl(row.SourceUrl), Fetched_at = row.FetchedAt, Passages = [] };
        var json = JsonNode.Parse(row.ProvenanceJson)!.AsObject();
        if (json["version"]?.GetValue<int>() != 1) throw new InvalidDataException("Unknown evidence provenance version");
        json.Remove("version");
        var source = json.Deserialize<Evidence>()!;
        source.Id = row.EvidenceId;
        source.Source_url = PublicViewerUrl(source.Source_url);
        source.Passages ??= [];
        return source;
    }

    public static string Encode(Evidence source)
    {
        // Extension data in the generated wire type belongs to the caller's contract, not to the stored snapshot.
        source.AdditionalProperties.Clear();
        foreach (var passage in source.Passages ?? []) passage.AdditionalProperties.Clear();
        var json = JsonSerializer.SerializeToNode(source)!.AsObject();
        json["version"] = 1;
        return json.ToJsonString();
    }

    public static IEnumerable<string> Parts(Evidence source) =>
        new[] { source.Body }.Concat((source.Passages ?? []).Select(p => p.Text));

    public static string Text(EvidenceRow row) => string.Join("\n\n", Parts(Read(row)).Distinct(StringComparer.Ordinal));

    public static Evidence FromFetch(EvidenceRow row, Data.Entities.LawChange law)
    {
        var normalized = Normalize(row.Body).Trim();
        var body = string.Concat(normalized.EnumerateRunes().Take(PassageLimit));
        return new Evidence
        {
            Id = row.EvidenceId, Kind = row.Kind, Title = row.Title, Body = body, Passages = [],
            Content_level = EvidenceContent_level.Source_text, Source_id = law.LawId,
            Source_mst = string.IsNullOrEmpty(law.Mst) ? null : law.Mst,
            Source_url = PublicViewerUrl(string.IsNullOrEmpty(law.Mst)
                ? $"https://www.law.go.kr/법령/(법령ID){Uri.EscapeDataString(law.LawId)}"
                : $"https://www.law.go.kr/법령/(일련번호){Uri.EscapeDataString(law.Mst)}"),
            Effective_date = law.EffectiveDate is { } d ? new DateTimeOffset(d.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) : null,
            Fetched_at = row.FetchedAt, Source_sha256 = Digest(normalized), Body_sha256 = Digest(body),
            Truncated = normalized.Length != body.Length,
        };
    }

    [GeneratedRegex(@"\A/(?:법령/\((?:법령ID|일련번호)\)|(?:판례|행정규칙)/\(일련번호\))[0-9]+\z")]
    private static partial Regex PublicPermalink();

    // Rebuild links from public identifiers. Never store the original authority, query or fragment.
    private static string? PublicViewerUrl(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") ||
            uri.IdnHost is not ("www.law.go.kr" or "law.go.kr") || !uri.IsDefaultPort ||
            uri.UserInfo.Length != 0 || uri.Fragment.Length != 0)
            return null;

        var origin = $"{uri.Scheme}://{uri.IdnHost}";
        var path = Uri.UnescapeDataString(uri.AbsolutePath);
        if (uri.Query.Length == 0) return PublicPermalink().IsMatch(path) ? origin + path : null;
        if (path != "/DRF/lawService.do") return null;

        var query = QueryHelpers.ParseQuery(uri.Query);
        if (query.Any(p => p.Value.Count != 1) || !query.TryGetValue("target", out var targets)) return null;
        var target = targets[0];
        if (target is not ("law" or "oldAndNew" or "prec" or "admrul")) return null;
        var idName = query.ContainsKey("ID") ? "ID" : "MST";
        if (idName == "MST" && target is not ("law" or "oldAndNew")) return null;
        if (!query.TryGetValue(idName, out var ids) || ids[0] is not { Length: > 0 } id || !id.All(char.IsAsciiDigit))
            return null;
        var hasType = query.TryGetValue("type", out var types);
        if (query.Count != (hasType ? 3 : 2) || (hasType && types[0] is not ("HTML" or "XML" or "JSON")))
            return null;
        var link = $"{origin}{path}?target={target}&{idName}={id}";
        return hasType ? $"{link}&type={types[0]}" : link;
    }

    private static bool IsListing(Evidence e) => e.Content_level == EvidenceContent_level.Discovery ||
        (e.Content_level == EvidenceContent_level.Legacy &&
            (e.Kind is "precedent" or "subordinate" || e.Id.StartsWith("prec:") || e.Id.StartsWith("sub:")));

    public static void Validate(Evidence e, LawSummary law)
    {
        e.Passages ??= [];
        if (e.Source_url != null)
            e.Source_url = PublicViewerUrl(e.Source_url) ?? throw new EvidenceHold("UNSAFE_SOURCE_DATA");
        if (e.Body_sha256 != null && e.Body_sha256 != Digest(e.Body)) throw new EvidenceHold("EVIDENCE_CONFLICT");
        if (e.Content_level == EvidenceContent_level.Source_text &&
            (string.IsNullOrEmpty(e.Source_sha256) || string.IsNullOrEmpty(e.Body_sha256)))
            throw new EvidenceHold("EVIDENCE_CONFLICT");
        var id = e.Id.Split(':', 3);
        if (id.Length == 3 && id[0] is "law" or "oldnew" && id[1] == law.Law_id &&
            Disagrees(e.Source_mst, law.Mst)) throw new EvidenceHold("EVIDENCE_CONFLICT");
        if (e.Passages.Count > 2 || e.Passages.Any(p => p.Text.EnumerateRunes().Count() > PassageLimit)
            || (e.Content_level == EvidenceContent_level.Source_text && e.Body.EnumerateRunes().Count() > PassageLimit))
            throw new EvidenceHold("CONTEXT_BUDGET_EXCEEDED");
        if (e.Passages.Any(p => p.Body_sha256 != Digest(p.Text) || p.Source_sha256 != e.Source_sha256))
            throw new EvidenceHold("EVIDENCE_CONFLICT");
    }

    private static bool Disagrees(string? a, string? b) => a != null && b != null && a != b;

    public static void CheckIdentities(IReadOnlyList<Evidence> sources)
    {
        if (sources.Select(e => e.Source_mst).Where(x => x != null).Distinct().Skip(1).Any() ||
            sources.Select(e => e.Source_sha256 ??
                (e.Content_level == EvidenceContent_level.Legacy && !IsListing(e) ? Digest(e.Body) : null))
                .Where(x => x != null).Distinct().Skip(1).Any())
            throw new EvidenceHold("EVIDENCE_CONFLICT");
        var pinned = sources.FirstOrDefault(e => e.Content_level == EvidenceContent_level.Source_text);
        if (pinned != null && sources.Any(e => e.Content_level == EvidenceContent_level.Legacy && !IsListing(e)
            && Digest(e.Body) != pinned.Source_sha256))
            throw new EvidenceHold("EVIDENCE_CONFLICT");
    }

    public static Evidence Merge(Evidence current, Evidence incoming)
    {
        if (Disagrees(current.Source_mst, incoming.Source_mst) || Disagrees(current.Source_sha256, incoming.Source_sha256))
            throw new EvidenceHold("EVIDENCE_CONFLICT");
        if (IsListing(incoming)) return current;
        if (IsListing(current)) return WithId(incoming, current.Id);

        // A legacy excerpt cannot prove the full hash of a pinned source. Never attach an MST to that body.
        if (current.Content_level == EvidenceContent_level.Legacy && incoming.Content_level == EvidenceContent_level.Source_text)
        {
            if (Digest(current.Body) != incoming.Source_sha256) throw new EvidenceHold("EVIDENCE_CONFLICT");
            return WithId(incoming, current.Id);
        }
        if (incoming.Content_level == EvidenceContent_level.Legacy)
        {
            if (current.Source_sha256 != null && Digest(incoming.Body) != current.Source_sha256)
                throw new EvidenceHold("EVIDENCE_CONFLICT");
            return current;
        }
        if (current.Source_mst == null && incoming.Source_mst != null)
        {
            if (current.Source_sha256 != incoming.Source_sha256) throw new EvidenceHold("EVIDENCE_CONFLICT");
            (current, incoming) = (WithId(incoming, current.Id), current);
        }

        var known = Parts(current).Select(Digest).ToHashSet();
        foreach (var text in Parts(incoming))
        {
            var hash = Digest(text);
            if (!known.Add(hash) || current.Body.Contains(text, StringComparison.Ordinal)) continue;
            if (current.Passages.Count >= 2) throw new EvidenceHold("CONTEXT_BUDGET_EXCEEDED");
            current.Passages.Add(new EvidencePassage { Text = text, Body_sha256 = hash, Source_sha256 = incoming.Source_sha256! });
        }
        if (current.Truncated || incoming.Truncated)
            current.Truncated = current.Source_sha256 != Digest(current.Body);
        return current;
    }

    private static Evidence WithId(Evidence source, string id)
    {
        source.Id = id;
        return source;
    }
}
