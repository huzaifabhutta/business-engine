namespace Engine.Runtime.Online;

/// <summary>What came in one way.</summary>
/// <param name="Method">Such as "Cash".</param>
/// <param name="Amount">Received minus given back.</param>
public sealed record NightPayment(string Method, decimal Amount);
