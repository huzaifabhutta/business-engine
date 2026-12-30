using Engine.Contracts.Reports;

namespace Engine.Contracts.Findings;

/// <summary>Finds something worth telling an owner. Used by the engine itself and by modules.</summary>
public interface IFindingSource
{
    /// <summary>The permission a user needs to be told.</summary>
    string RequiredPermission { get; }

    /// <summary>Looks for findings. Finding nothing is a good answer: it is better to say nothing than something that is not sure.</summary>
    /// <param name="basis">What was sold, now and before.</param>
    /// <param name="reader">Reads everything else, such as the own tables of a module.</param>
    /// <param name="cancel">Stops the work.</param>
    /// <returns>The findings, the most important ones first.</returns>
    Task<IReadOnlyList<Finding>> FindAsync(FindingBasis basis, IReportReader reader, CancellationToken cancel);
}
