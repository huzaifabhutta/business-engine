using Engine.Contracts.Commands;
using Engine.Runtime.Commands;
using Engine.Runtime.Modules;
using Engine.Storage;
using Engine.Storage.Tests.Documents;

// Makes sales without stopping, and says when each one starts and when it is confirmed. A test kills it at any moment.
// Arguments: connection string, business ID, site ID, node ID.
var ids = new SystemIdSource(TimeProvider.System);
var database = new SqliteDatabase(args[0], Guid.Parse(args[3]), TimeProvider.System, ids);
var engine = new CommandEngine(database, TimeProvider.System, ModuleHost.None, [new RecordSaleHandler(TimeProvider.System, new NoticeList())]);
var output = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };

while (true)
{
    var sale = Guid.NewGuid();
    output.WriteLine($"started {sale}");
    var context = new CommandContext(sale, Guid.Parse(args[1]), Guid.Parse(args[2]), Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow);
    await engine.ExecuteAsync(new RecordSale(sale, Lines: 10), context);
    output.WriteLine($"confirmed {sale}");
}
