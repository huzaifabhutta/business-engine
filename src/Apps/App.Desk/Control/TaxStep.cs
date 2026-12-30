namespace App.Desk.Control;

/// <summary>What has to be right before real sales begin.</summary>
internal enum TaxStep
{
    /// <summary>Each counter has its number from the tax authority.</summary>
    Numbers,

    /// <summary>Each kind of tax has its code.</summary>
    Codes,

    /// <summary>The program of the authority answers on this computer.</summary>
    Program,

    /// <summary>Somebody confirmed the tax rates.</summary>
    Rates,
}
