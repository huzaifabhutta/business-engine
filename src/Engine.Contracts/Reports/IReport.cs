namespace Engine.Contracts.Reports;

/// <summary>A report. Used by the engine's own reports and by modules.</summary>
public interface IReport
{
    /// <summary>An engine or module name. The app looks up its label.</summary>
    string Name { get; }

    /// <summary>The permission a user needs to see it.</summary>
    string RequiredPermission { get; }

    /// <summary>Works out the figures.</summary>
    /// <param name="request">The sites and dates.</param>
    /// <param name="reader">The only source of data.</param>
    /// <param name="cancel">Stops the report.</param>
    /// <returns>The figures.</returns>
    Task<ReportTable> RunAsync(ReportRequest request, IReportReader reader, CancellationToken cancel);
}
