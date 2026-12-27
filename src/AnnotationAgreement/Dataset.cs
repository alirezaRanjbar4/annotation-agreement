using System.Text;
using System.Text.Json;

namespace AnnotationAgreement;

public sealed record Annotation(string Id, string? AnnotatorA, string? AnnotatorB);

public static class Dataset
{
    public const int MaxRows = 100_000;
    public const int MaxLabels = 256;
    private const int MaxLineLength = 65_536;

    public static IReadOnlyList<Annotation> Read(TextReader reader)
    {
        var rows = new List<Annotation>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var labels = new HashSet<string>(StringComparer.Ordinal);
        var lineNumber = 0;
        foreach (var line in ReadLines(reader))
        {
            lineNumber++;
            if (lineNumber > MaxRows) throw Invalid(lineNumber, "row limit exceeded");
            try
            {
                using var document = JsonDocument.Parse(line);
                var root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object) throw Invalid(lineNumber, "expected an object");
                var names = new HashSet<string>(StringComparer.Ordinal);
                foreach (var property in root.EnumerateObject())
                {
                    if (!names.Add(property.Name)) throw Invalid(lineNumber, "duplicate property");
                    if (property.Name is not ("id" or "annotatorA" or "annotatorB"))
                        throw Invalid(lineNumber, "unexpected property");
                }
                if (names.Count != 3) throw Invalid(lineNumber, "id, annotatorA and annotatorB are required");
                var id = ReadString(root.GetProperty("id"), lineNumber, "id", 256, false)!;
                var a = ReadString(root.GetProperty("annotatorA"), lineNumber, "annotatorA", 128, true);
                var b = ReadString(root.GetProperty("annotatorB"), lineNumber, "annotatorB", 128, true);
                if (!ids.Add(id)) throw Invalid(lineNumber, "duplicate id");
                if (a is not null) labels.Add(a);
                if (b is not null) labels.Add(b);
                if (labels.Count > MaxLabels) throw Invalid(lineNumber, "label limit exceeded");
                rows.Add(new Annotation(id, a, b));
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException)
            {
                throw Invalid(lineNumber, "invalid JSON");
            }
        }
        if (rows.Count == 0) throw Invalid(1, "empty dataset");
        return rows;
    }

    private static IEnumerable<string> ReadLines(TextReader reader)
    {
        var line = new StringBuilder();
        var buffer = new char[4096];
        var lineNumber = 1;
        var afterCarriageReturn = false;
        int read;
        while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
        {
            for (var i = 0; i < read; i++)
            {
                var ch = buffer[i];
                var skip = afterCarriageReturn && ch == '\n';
                afterCarriageReturn = ch == '\r';
                if (skip) continue;
                if (ch is '\n' or '\r')
                {
                    yield return line.ToString();
                    line.Clear();
                    lineNumber++;
                    continue;
                }
                if (line.Length == MaxLineLength) throw Invalid(lineNumber, "line length limit exceeded");
                line.Append(ch);
            }
        }
        if (line.Length > 0) yield return line.ToString();
    }

    private static string? ReadString(JsonElement value, int line, string name, int maxLength, bool nullable)
    {
        if (nullable && value.ValueKind == JsonValueKind.Null) return null;
        if (value.ValueKind != JsonValueKind.String) throw Invalid(line, name + " must be a string" + (nullable ? " or null" : ""));
        var text = value.GetString()!;
        if (string.IsNullOrWhiteSpace(text) || text != text.Trim() || text.Length > maxLength)
            throw Invalid(line, name + " is empty, padded, or too long");
        return text;
    }

    private static InvalidDataException Invalid(int line, string reason) =>
        new($"Line {line}: {reason}.");
}
