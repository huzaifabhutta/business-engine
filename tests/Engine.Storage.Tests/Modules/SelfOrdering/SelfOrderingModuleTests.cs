using Engine.Contracts.Modules;
using Modules.SelfOrdering;

namespace Engine.Storage.Tests.Modules.SelfOrdering;

public sealed class SelfOrderingModuleTests(PostgresServer server) : ModuleRules(server)
{
    protected override IModule CreateModule() => new SelfOrderingModule();
}
