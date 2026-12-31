namespace App.Desk.Control;

/// <summary>The pages of the control panel. Each is about one thing.</summary>
internal enum ControlPage
{
    /// <summary>Whether everything works, and what to do if not.</summary>
    Overview,

    /// <summary>Phones, tablets and counters, and how a new one connects.</summary>
    Phones,

    /// <summary>The printers.</summary>
    Printers,

    /// <summary>The connection to the tax authority.</summary>
    Tax,

    /// <summary>The backup and the online copy.</summary>
    Backup,

    /// <summary>What helps if something is wrong, and what only technicians need.</summary>
    Help,
}
