using System.Globalization;
using System.Text;
using System.Text.Json;

namespace AnnotationAgreement;

public static class Cli
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private const string Usage = "Usage: annotation-agreement validate|audit|review <file.jsonl|-> [--limit N]";

    public static int Run(string[] args, TextReader input, TextWriter output, TextWriter error)
    {
        if (args.Length == 1 && args[0] == "--help") { output.WriteLine(Usage); return 0; }
        if (args.Length == 1 && args[0] == "--version")
        {
            output.WriteLine(typeof(Cli).Assembly.GetName().Version?.ToString(3) ?? "unknown");
            return 0;
        }
        if (args.Length < 2 || args[0] is not ("validate" or "audit" or "review"))
        {
            error.WriteLine(Usage);
            return 2;
        }
        var limit = 100;
        if (args.Length != 2 &&
            !(args[0] == "review" && args.Length == 4 && args[2] == "--limit" &&
              int.TryParse(args[3], NumberStyles.None, CultureInfo.InvariantCulture, out limit) &&
              limit is >= 1 and <= Dataset.MaxRows))
        {
            error.WriteLine(Usage);
            return 2;
        }

        try
        {
            using var file = args[1] == "-" ? null : new StreamReader(args[1], new UTF8Encoding(false, true));
            var rows = Dataset.Read(file ?? input);
            if (args[0] == "validate")
                output.WriteLine(JsonSerializer.Serialize(new { valid = true, rows = rows.Count }, JsonOptions));
            else if (args[0] == "audit")
                output.WriteLine(JsonSerializer.Serialize(Agreement.Audit(rows), JsonOptions));
            else
                foreach (var row in Agreement.Disagreements(rows).Take(limit))
                    output.WriteLine(JsonSerializer.Serialize(row, JsonOptions));
            return 0;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or DecoderFallbackException)
        {
            error.WriteLine(ex.Message);
            return 2;
        }
    }
}
