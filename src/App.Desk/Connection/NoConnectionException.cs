namespace App.Desk.Connection;

/// <summary>The site did not answer, also not after several tries.</summary>
/// <param name="inner">What went wrong.</param>
internal sealed class NoConnectionException(Exception? inner) : Exception("The site did not answer.", inner);
