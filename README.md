# Annotation Agreement

An offline .NET tool for checking two rounds of human labels before training or evaluating a classifier. It validates JSONL, reports nominal Cohen's kappa and exports disagreements for review.

## Run from source

Requires the .NET 10 SDK.

```sh
dotnet run --project src/AnnotationAgreement -- validate examples/annotations.jsonl
dotnet run --project src/AnnotationAgreement -- audit examples/annotations.jsonl
dotnet run --project src/AnnotationAgreement -- review examples/annotations.jsonl --limit 20
```

The example has five rows, three paired labels, two agreements and one disagreement. Its kappa is 0.4. Review prints the third row as JSONL.

## Install the package

Download `AnnotationAgreement.Tool.0.1.0.nupkg` from the [release page](https://github.com/alirezaRanjbar4/annotation-agreement/releases/tag/v0.1.0) into a directory, then run

```sh
dotnet tool install --global AnnotationAgreement.Tool --version 0.1.0 --add-source <package-directory>
annotation-agreement --version
```

The tool requires a .NET 10 runtime. Use `-` as the input path to read UTF-8 JSONL from standard input. The source reader accepts an optional UTF-8 BOM and rejects malformed bytes and UTF-16. It enforces the line limit while reading, including on standard input.

## Input and output

Each line must be an object with exactly three properties. Labels are case sensitive. Use null for a missing annotation.

```json
{"id":"sample-001","annotatorA":"positive","annotatorB":"negative"}
```

- IDs must be unique. IDs and labels must be nonempty and have no surrounding whitespace. IDs are limited to 256 characters and labels to 128.
- The limit is 100,000 rows, 256 distinct labels and 65,536 characters per line. Blank lines and unknown properties are rejected.
- `validate` prints the row count. `audit` prints one JSON object with coverage, paired agreement, label counts and a sparse matrix. Matrix rows are annotator A and columns are annotator B.
- `review` prints paired disagreements in input order, up to 100 by default. Set `--limit N` to change the limit. Missing labels are excluded.
- Exit 0 means success. Exit 2 means invalid arguments, input or file access. Disagreement itself does not change the exit code.

Kappa is computed on paired labels only as (observed agreement − expected agreement) / (1 − expected agreement). The implementation computes the numerator and denominator from integer counts before dividing, preserving precision when one label dominates. It is null when no paired labels exist or expected agreement is 1. This is unweighted nominal kappa for two annotators. It does not measure label correctness, handle multilabel data or adjudicate decisions automatically.

Review output includes IDs and labels. Choose IDs suitable for sharing before exporting it. Inputs are read locally and never modified.

## Development

```sh
dotnet test tests/AnnotationAgreement.Tests/AnnotationAgreement.Tests.csproj -c Release
dotnet pack src/AnnotationAgreement/AnnotationAgreement.csproj -c Release -o artifacts
```

See [CHANGELOG](CHANGELOG.md) for release scope. Licensed under MIT.

## Metric reference

[Cohen's kappa in scikit-learn](https://scikit-learn.org/stable/modules/generated/sklearn.metrics.cohen_kappa_score.html) describes the chance agreement calculation used here.
