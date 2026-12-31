using App.Release;

const string Usage =
    """
    App.Release --new-key PRIVATE-KEY-FILE PUBLIC-KEY-FILE
    App.Release --pack FOLDER VERSION x64|arm64 PRIVATE-KEY-FILE TARGET-FOLDER PROGRAM

    --new-key makes the pair of keys for updates. Whoever has the private key can install programs at every customer, so it stays away from
      the repository and from every server. If it is lost, no installed program accepts an update any more.
    --pack makes a signed update from a built program. PROGRAM names the edition, such as BusinessEngine (src/Businesses/*/Edition.props).
    """;

try
{
    switch (args)
    {
        case ["--new-key", var privateFile, var publicFile]:
            PackageWriter.CreateKey(privateFile, publicFile);
            return 0;
        case ["--pack", var folder, var version, "x64" or "arm64", var privateFile, var target, var program]:
            Console.WriteLine(PackageWriter.Pack(folder, version, args[3], privateFile, target, program));
            return 0;
        default:
            Console.WriteLine(Usage);
            return 2;
    }
}
catch (IOException problem)
{
    Console.Error.WriteLine(problem.Message);
    return 1;
}
