using Engine.Contracts.Security;
using Engine.Storage.Team;

namespace App.Admin.Team;

/// <summary>Signs somebody of the team in.</summary>
/// <param name="Name">Their name for signing in.</param>
/// <param name="Password">The password.</param>
/// <param name="SecondStep">The six digits of their authenticator app.</param>
internal sealed record EnterTeam(string Name, SecretText Password, SecretText SecondStep);

/// <summary>Reads what somebody needs to join.</summary>
/// <param name="Code">The code of the link.</param>
internal sealed record ReadTeamInvitation(SecretText Code);

/// <summary>Joins the team.</summary>
/// <param name="Code">The code of the link.</param>
/// <param name="Password">The new password.</param>
/// <param name="SecondStep">The six digits of the authenticator app, which proves that it was set up.</param>
internal sealed record JoinTeam(SecretText Code, SecretText Password, SecretText SecondStep);

/// <summary>Adds somebody.</summary>
/// <param name="Name">What they are called.</param>
/// <param name="SignInName">What they type to sign in.</param>
/// <param name="Role">What they may do.</param>
internal sealed record NewMember(string Name, string SignInName, TeamRole Role);

/// <summary>Names somebody of the team.</summary>
/// <param name="MemberId">Who.</param>
internal sealed record OneMember(Guid MemberId);

/// <summary>What somebody needs to join.</summary>
/// <param name="Name">Their name.</param>
/// <param name="SignInName">What they will type to sign in.</param>
/// <param name="Secret">What the authenticator app needs.</param>
internal sealed record InvitationAnswer(string Name, string SignInName, string Secret);

/// <summary>Who is signed in.</summary>
/// <param name="Name">Their name.</param>
/// <param name="Role">What they may do.</param>
internal sealed record PersonAnswer(string Name, TeamRole Role);

/// <summary>Somebody in the list of the team.</summary>
/// <param name="MemberId">Who.</param>
/// <param name="Name">Their name.</param>
/// <param name="SignInName">What they type to sign in.</param>
/// <param name="Role">What they may do.</param>
/// <param name="HasJoined">Whether they chose a password already.</param>
internal sealed record MemberAnswer(Guid MemberId, string Name, string SignInName, TeamRole Role, bool HasJoined);

/// <summary>Something that was done.</summary>
/// <param name="Who">Who did it.</param>
/// <param name="Action">What, such as "payment.recorded".</param>
/// <param name="Business">The name of the business, or null.</param>
/// <param name="Site">The name of the branch, or null.</param>
/// <param name="Details">What else belongs to it.</param>
/// <param name="DoneAt">When.</param>
internal sealed record ActionAnswer(string Who, string Action, string? Business, string? Site, System.Text.Json.JsonElement Details, DateTimeOffset DoneAt);
