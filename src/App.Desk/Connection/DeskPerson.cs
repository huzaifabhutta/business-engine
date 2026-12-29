using Engine.Contracts.Security;

namespace App.Desk.Connection;

/// <summary>Someone who is signed in.</summary>
/// <param name="Info">Who.</param>
/// <param name="Code">Proves it.</param>
internal sealed record DeskPerson(StaffInfo Info, string Code);
