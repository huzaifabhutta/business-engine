namespace Engine.Contracts.Findings;

/// <summary>
/// Decides whether a difference is worth a sentence, for the engine and all modules alike. Guests and customers come by chance, so
/// small numbers go up and down without any reason. Both rules are deliberately strict: a wrong sentence costs more trust than a missing one.
/// </summary>
public static class Yardstick
{
    private const int FewestTimes = 5;
    private const int FewestChances = 50;
    private const int TimesAsMany = 3;

    /// <summary>
    /// Tells whether something happened clearly more or less often than before: by at least a fifth, and by more than chance would
    /// explain in about 370 of 371 cases (three standard deviations of the difference of two counts).
    /// </summary>
    /// <param name="before">How often it happened before.</param>
    /// <param name="now">How often it happened now, in as much time.</param>
    /// <returns>True if it is worth a sentence.</returns>
    public static bool IsClearlyDifferent(int before, int now)
    {
        var difference = Math.Abs((long)now - before);
        return difference * 5 >= before && difference * difference >= 9 * ((long)now + before) && difference > 0;
    }

    /// <summary>
    /// Tells whether clearly more or less was sold: by at least a tenth, and by more than chance would explain. The amounts of bills differ
    /// too, so a total goes up and down more than the number of bills.
    /// </summary>
    /// <param name="before">What was sold before.</param>
    /// <param name="billsBefore">With how many bills.</param>
    /// <param name="now">What was sold now, in as much time.</param>
    /// <param name="billsNow">With how many bills.</param>
    /// <returns>True if it is worth a sentence.</returns>
    public static bool IsTotalClearlyDifferent(decimal before, int billsBefore, decimal now, int billsNow)
    {
        if (before <= 0 || now <= 0 || billsBefore <= 0 || billsNow <= 0) return false;
        var difference = Math.Abs(now - before);
        var averageBill = (before + now) / ((long)billsBefore + billsNow);
        var bills = difference / averageBill;
        return difference * 10 >= before && bills * bills >= 18 * ((decimal)billsBefore + billsNow);
    }

    /// <summary>Tells whether something happens to one person far more often than to all others together, for as much work.</summary>
    /// <param name="times">How often it happened to the person.</param>
    /// <param name="chances">How often it could have, for example the number of bills.</param>
    /// <param name="timesOfOthers">How often it happened to all others.</param>
    /// <param name="chancesOfOthers">How often it could have.</param>
    /// <returns>How often it would be expected, or null if it is nothing special or if there is too little to judge.</returns>
    public static decimal? FindExpected(int times, int chances, int timesOfOthers, int chancesOfOthers)
    {
        if (times < FewestTimes || chances < FewestChances || chancesOfOthers < FewestChances) return null;
        var expected = (decimal)timesOfOthers * chances / chancesOfOthers;
        return times >= TimesAsMany * expected && IsClearlyDifferent((int)decimal.Ceiling(expected), times)
            ? decimal.Round(expected, 1, MidpointRounding.AwayFromZero)
            : null;
    }
}
