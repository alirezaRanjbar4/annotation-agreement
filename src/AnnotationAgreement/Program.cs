using AnnotationAgreement;

using var input = args.Length > 1 && args[1] == "-" ? Cli.OpenInput(Console.OpenStandardInput()) : null;
return Cli.Run(args, input ?? TextReader.Null, Console.Out, Console.Error);
