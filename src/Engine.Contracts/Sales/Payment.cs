namespace Engine.Contracts.Sales;

/// <summary>Money received for an order or sale.</summary>
/// <param name="Method">How it was paid.</param>
/// <param name="Amount">In rupees.</param>
/// <param name="Reference">The bank's or wallet's number, used to match the money later.</param>
public sealed record Payment(PaymentMethod Method, decimal Amount, string? Reference);
