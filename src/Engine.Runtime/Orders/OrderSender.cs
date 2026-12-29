namespace Engine.Runtime.Orders;

/// <summary>Someone who asked for a part of an order over the internet, and was accepted.</summary>
/// <param name="Sender">What their phone or computer is known by. It says nothing about the person.</param>
/// <param name="AcceptedBy">Who of the staff accepted them first.</param>
public sealed record OrderSender(string Sender, Guid AcceptedBy);
