using App.Site;

if (SiteNodeOptions.Read(args) is { } options) return await SiteProgram.RunAsync(options with { Connectors = ShippedConnectors.All });
await Console.Error.WriteLineAsync(SiteNodeOptions.Usage);
return 2;
