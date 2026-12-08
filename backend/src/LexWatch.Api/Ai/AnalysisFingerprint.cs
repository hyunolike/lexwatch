using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LexWatch.Api.Ai;

/// <summary>The Python service hashes its typed business request with json.dumps(ensure_ascii=True, sort_keys=True).</summary>
public static class AnalysisFingerprint
{
    public static string Compute(AnalyzeRequest request) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes(Canonical(request))));

    public static string Canonical(AnalyzeRequest request)
    {
        var projection = JsonSerializer.SerializeToNode(request)!.AsObject();
        projection.Remove("analysis_id");
        projection.Remove("input_fingerprint");
        projection.Remove("graph_version");
        var items = projection["evidence"]!.AsArray();
        foreach (var (item, node) in request.Evidence.Zip(items))
        {
            node!["passages"] ??= new JsonArray();
            node["fetched_at"] = item.Fetched_at?.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        }
        var result = new StringBuilder();
        Append(result, JsonSerializer.SerializeToElement(projection));
        return result.ToString();
    }

    private static void Append(StringBuilder result, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                result.Append('{');
                var first = true;
                foreach (var p in element.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    if (!first) result.Append(',');
                    first = false;
                    AppendString(result, p.Name);
                    result.Append(':');
                    Append(result, p.Value);
                }
                result.Append('}');
                break;
            case JsonValueKind.Array:
                result.Append('[');
                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    if (index++ != 0) result.Append(',');
                    Append(result, item);
                }
                result.Append(']');
                break;
            case JsonValueKind.String:
                AppendString(result, element.GetString()!);
                break;
            default:
                result.Append(element.GetRawText());
                break;
        }
    }

    private static void AppendString(StringBuilder result, string value)
    {
        result.Append('"');
        foreach (char c in value)
        {
            switch (c)
            {
                case '"': result.Append("\\\""); break;
                case '\\': result.Append("\\\\"); break;
                case '\b': result.Append("\\b"); break;
                case '\f': result.Append("\\f"); break;
                case '\n': result.Append("\\n"); break;
                case '\r': result.Append("\\r"); break;
                case '\t': result.Append("\\t"); break;
                case < ' ' or > '~': result.Append("\\u").Append(((int)c).ToString("x4")); break;
                default: result.Append(c); break;
            }
        }
        result.Append('"');
    }
}
