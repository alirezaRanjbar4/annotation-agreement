namespace AnnotationAgreement;

public sealed record LabelCount(string Label, int AnnotatorA, int AnnotatorB);
public sealed record Cell(string AnnotatorA, string AnnotatorB, int Count);
public sealed record AuditReport(
    int Total, int Paired, int OnlyA, int OnlyB, int Neither,
    int Agreements, int Disagreements, double? ObservedAgreement,
    double? ExpectedAgreement, double? CohensKappa,
    IReadOnlyList<LabelCount> Labels, IReadOnlyList<Cell> Matrix);

public static class Agreement
{
    public static AuditReport Audit(IReadOnlyList<Annotation> rows)
    {
        int paired = 0, onlyA = 0, onlyB = 0, neither = 0, agreements = 0;
        var countsA = new Dictionary<string, int>(StringComparer.Ordinal);
        var countsB = new Dictionary<string, int>(StringComparer.Ordinal);
        var cells = new Dictionary<(string A, string B), int>();
        foreach (var row in rows)
        {
            var a = row.AnnotatorA;
            var b = row.AnnotatorB;
            if (a is null && b is null) { neither++; continue; }
            if (b is null) { onlyA++; continue; }
            if (a is null) { onlyB++; continue; }
            paired++;
            if (StringComparer.Ordinal.Equals(a, b)) agreements++;
            countsA[a] = countsA.GetValueOrDefault(a) + 1;
            countsB[b] = countsB.GetValueOrDefault(b) + 1;
            cells[(a, b)] = cells.GetValueOrDefault((a, b)) + 1;
        }

        var labels = countsA.Keys.Union(countsB.Keys, StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .Select(label => new LabelCount(label, countsA.GetValueOrDefault(label), countsB.GetValueOrDefault(label)))
            .ToArray();
        var matrix = cells.OrderBy(x => x.Key.A, StringComparer.Ordinal)
            .ThenBy(x => x.Key.B, StringComparer.Ordinal)
            .Select(x => new Cell(x.Key.A, x.Key.B, x.Value)).ToArray();
        double? observed = null, expected = null, kappa = null;
        if (paired > 0)
        {
            observed = (double)agreements / paired;
            // Keep the numerator and denominator exact until division, even for rare labels.
            var possible = (long)paired * paired;
            var chance = labels.Sum(x => (long)x.AnnotatorA * x.AnnotatorB);
            expected = (double)chance / possible;
            if (chance < possible)
                kappa = (double)((long)agreements * paired - chance) / (possible - chance);
        }
        return new AuditReport(rows.Count, paired, onlyA, onlyB, neither, agreements,
            paired - agreements, observed, expected, kappa, labels, matrix);
    }

    public static IEnumerable<Annotation> Disagreements(IEnumerable<Annotation> rows) =>
        rows.Where(row => row.AnnotatorA is not null && row.AnnotatorB is not null &&
            !StringComparer.Ordinal.Equals(row.AnnotatorA, row.AnnotatorB));
}
