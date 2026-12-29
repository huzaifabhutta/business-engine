namespace Engine.Runtime.Requests;

/// <summary>What became of an order that a customer asked for over the internet. Only the first of the last four counts.</summary>
public enum RequestState
{
    /// <summary>The site has not answered yet.</summary>
    Requested,

    /// <summary>The site makes it. From then on, the order belongs to the site.</summary>
    Accepted,

    /// <summary>The site does not make it.</summary>
    Refused,

    /// <summary>The customer did not want it any more.</summary>
    Withdrawn,

    /// <summary>The site did not answer in time.</summary>
    TimedOut,
}
