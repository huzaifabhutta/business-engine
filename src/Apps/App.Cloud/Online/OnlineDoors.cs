using App.Shipped;
using App.Web.Operations;
using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Runtime;
using Engine.Runtime.Online;
using Engine.Runtime.Security;

namespace App.Cloud.Online;

/// <summary>What exists only over the internet: joining, signing in, and inviting another owner.</summary>
internal sealed class OnlineDoors(OnlineReader reader, PinHasher hasher, IReadOnlyList<SupportMember> support, IIdSource ids, RegistrationLimit limit, IReadOnlyList<Kind> kinds)
{
    /// <summary>In mobile networks, several businesses can come from the same address.</summary>
    internal const int RegistrationsInHour = 5;

    public IReadOnlyList<Operation> Create(IEngine engine) =>
    [
        Door<ReadInvitation, InvitationAnswer>("ReadInvitation", isCommand: false, ProofNeeded.Nothing, (query, _, cancel) => ReadAsync(query, cancel)),
        Door<Register, InvitationLink>("Register", isCommand: true, ProofNeeded.Nothing, (command, context, cancel) => RegisterAsync(engine, command, context, cancel))
            with { MostInHour = RegistrationsInHour },
        Door<CreateConnectionCode, ConnectionCodeAnswer>("CreateConnectionCode", isCommand: true, ProofNeeded.Person, async (command, context, cancel) =>
        {
            var code = await engine.ExecuteAsync(command, context, cancel).ConfigureAwait(false);
            return new ConnectionCodeAnswer(code.Code.Reveal(), code.EndsAt);
        }),
        Door<Join, OnlineSignIn>("Join", isCommand: true, ProofNeeded.Nothing, (command, context, cancel) => JoinAsync(engine, command, context, cancel)),
        Door<SignInWithPassword, OnlineSignIn>(
            "SignInWithPassword", isCommand: true, ProofNeeded.Nothing, (command, context, cancel) => SignInAsync(engine, command, context, cancel)),
        Door<InviteOwner, InvitationLink>("InviteOwner", isCommand: true, ProofNeeded.Person, async (command, context, cancel) =>
            InvitationLink.Create(context.BusinessId, context.SiteId, await engine.ExecuteAsync(command, context, cancel).ConfigureAwait(false))),
        Door<AllowSupport, SupportCodeAnswer>("AllowSupport", isCommand: true, ProofNeeded.Person, (command, context, cancel) => AllowAsync(engine, command, context, cancel)),
        Door<VisitAsSupport, OnlineSignIn>("VisitAsSupport", isCommand: true, ProofNeeded.Nothing, (command, context, cancel) => VisitAsync(engine, command, context, cancel)),
    ];

    private static Operation Door<TInput, TResult>(
        string name, bool isCommand, ProofNeeded proof, Func<TInput, CommandContext, CancellationToken, Task<TResult>> run)
        where TResult : notnull =>
        new(name, isCommand, typeof(TInput), typeof(TResult), proof, async (input, context, cancel) => await run((TInput)input, context, cancel).ConfigureAwait(false));

    private async Task<InvitationAnswer> ReadAsync(ReadInvitation query, CancellationToken cancel)
    {
        var info = await reader.ReadInvitationAsync(query.Address, query.Code, cancel).ConfigureAwait(false);
        return new InvitationAnswer(info.BusinessName, info.Name, info.Language, info.Secret.Reveal());
    }

    private async Task<InvitationLink> RegisterAsync(IEngine engine, Register command, CommandContext context, CancellationToken cancel)
    {
        var owner = ids.Create();
        var settings = command.ToSettings(owner, kinds);
        limit.Count();
        var (business, site) = (ids.Create(), ids.Create());
        var invitation = await engine.ExecuteAsync(new RegisterBusiness(settings), Move(context, new OnlineAddress(business, site, owner)), cancel).ConfigureAwait(false);
        return InvitationLink.Create(business, site, invitation);
    }

    private static async Task<OnlineSignIn> JoinAsync(IEngine engine, Join command, CommandContext context, CancellationToken cancel)
    {
        var address = new OnlineAddress(command.BusinessId, command.SiteId, command.UserId);
        var result = await engine.ExecuteAsync(
            new JoinOnline(command.Code, command.SignInName, command.Password, command.SecondStep), Move(context, address), cancel).ConfigureAwait(false);
        return OnlineSignIn.From(result, address);
    }

    private async Task<OnlineSignIn> SignInAsync(IEngine engine, SignInWithPassword command, CommandContext context, CancellationToken cancel)
    {
        if (await reader.FindAddressAsync(command.SignInName, cancel).ConfigureAwait(false) is not { } address)
        {
            // Takes as long as a real check, so that nobody can find out which names exist.
            hasher.HashPassword(new SecretText("0123456789"));
            return OnlineSignIn.Wrong;
        }

        var result = await engine.ExecuteAsync(new SignInOnline(command.Password, command.SecondStep), Move(context, address), cancel).ConfigureAwait(false);
        return OnlineSignIn.From(result, address);
    }

    private static async Task<SupportCodeAnswer> AllowAsync(IEngine engine, AllowSupport command, CommandContext context, CancellationToken cancel)
    {
        var code = await engine.ExecuteAsync(command, context, cancel).ConfigureAwait(false);
        return new SupportCodeAnswer(code.Code.Reveal(), code.EndsAt);
    }

    private async Task<OnlineSignIn> VisitAsync(IEngine engine, VisitAsSupport command, CommandContext context, CancellationToken cancel)
    {
        var member = SupportMember.Find(support, command.Key) ?? throw new CommandRefusedException("support.not-allowed", "The owner has not allowed this, or the key is wrong.");
        var address = await reader.FindPermissionAsync(command.Code, cancel).ConfigureAwait(false);
        var result = await engine.ExecuteAsync(new VisitBusiness(command.Code, member.Name, command.Reason), Move(context, address), cancel).ConfigureAwait(false);
        return OnlineSignIn.From(result, address);
    }

    private static CommandContext Move(CommandContext context, OnlineAddress address) =>
        context with { BusinessId = address.BusinessId, SiteId = address.SiteId, UserId = address.UserId };
}
