using Engine.Contracts.Commands;
using Engine.Runtime;
using Engine.Runtime.Modules;
using Engine.Runtime.Security;
using Engine.Storage.Tests.Documents;

namespace Engine.Storage.Tests.Commands;

public sealed class HandlerListTests
{
    [Fact]
    public void Every_command_has_a_handler()
    {
        var commands = new[] { typeof(IEngine).Assembly, typeof(EngineHandlers).Assembly }.SelectMany(a => a.GetTypes())
            .Where(t => t.IsClass && t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(ICommand<>)));
        var handlers = EngineHandlers.CreateAll(
            new SystemIdSource(TimeProvider.System), new SystemSecretSource(), new PinHasher(new SystemSecretSource()), new NoticeList(), ModuleHost.None, TimeProvider.System);

        Assert.Equal(commands.Select(c => c.Name).Order(), handlers.Select(h => h.CommandType.Name).Order());
    }
}
