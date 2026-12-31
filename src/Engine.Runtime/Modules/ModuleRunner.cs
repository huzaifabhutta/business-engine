using Engine.Contracts.Commands;
using Engine.Contracts.Modules;
using Engine.Core.Refusals;
using Engine.Runtime.Jobs;
using Engine.Runtime.Settings;
using Engine.Runtime.Storage;

namespace Engine.Runtime.Modules;

/// <summary>Runs the code of modules, so that a bad module costs one command and not the whole shop.</summary>
internal static class ModuleRunner
{
    public static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(2);

    public static async Task<T> RunAsync<T>(
        ModuleRegistration module, Func<ModuleContext, CancellationToken, Task<T>> work, SiteMoment moment, IEngineTransaction transaction,
        CancellationToken cancel, ChangeNotes? changes = null, bool changesSettings = false)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeLimit);
        var turn = new ModuleTurn();
        var jobs = new JobList();
        T result;
        var context = new ModuleContext(
            moment.Context.BusinessId, moment.Context.SiteId, moment.Operator.UserId, moment.Time, moment.BusinessDate,
            new TemporaryTables(transaction.OpenTables(module.Structure), turn), new TemporaryOrders(transaction.Orders, turn), jobs)
        {
            Changes = changes ?? new ChangeNotes(),
            Items = new ItemBook(moment, transaction, turn, changesSettings),
            Parts = moment.Modules.Parts,
            SleepingAttributes = moment.Modules.SleepingAttributes,
        };
        try
        {
            // On another thread, so that even a module that never gives way is noticed.
            var token = limit.Token;
            result = await Task.Run(() => work(context, token), token).WaitAsync(token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
        {
            throw limit.IsCancellationRequested
                ? new RefusedException("module.too-slow", $"The module '{module.Name}' took too long, so nothing was saved.")
                : new RefusedException("module.failed", $"The module '{module.Name}' stopped, so nothing was saved.");
        }
        catch (Exception fault) when (fault is not (CommandRefusedException or RefusedException or OperationCanceledException))
        {
            throw new CommandRefusedException("module.failed", $"The module '{module.Name}' had a problem, so nothing was saved.", fault);
        }
        finally
        {
            // Before the transaction ends. Otherwise a module that is still busy could write into the next one.
            await turn.DisposeAsync().ConfigureAwait(false);
        }

        foreach (var job in jobs.Jobs) await JobRecorder.AddAsync(job, moment, transaction, cancel).ConfigureAwait(false);
        return result;
    }
}
