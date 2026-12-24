# Contributing

Use the .NET 10 SDK. Run the tests and formatting checks before opening a pull request.

    dotnet test tests/AnnotationAgreement.Tests/AnnotationAgreement.Tests.csproj -c Release
    dotnet format src/AnnotationAgreement/AnnotationAgreement.csproj --verify-no-changes
    dotnet format tests/AnnotationAgreement.Tests/AnnotationAgreement.Tests.csproj --verify-no-changes
    dotnet pack src/AnnotationAgreement/AnnotationAgreement.csproj -c Release -o artifacts
    pwsh -File examples/Smoke.ps1

Keep input validation strict and output deterministic. Changes to agreement metrics should include a small example with a hand-computed result and tests for missing labels and undefined kappa. Use synthetic data in examples and bug reports.

Open an issue with a minimal JSONL example and the expected output when reporting a bug.