namespace App.Site.Registration;

/// <summary>How far this computer is with taking the place of another one.</summary>
/// <param name="Step">What is going on.</param>
/// <param name="Records">How many records arrived since it was begun.</param>
/// <param name="Problem">Why it stopped, or null.</param>
/// <param name="BusinessId">The business, or null as long as no key was typed.</param>
/// <param name="SiteId">The site.</param>
public sealed record TakeoverState(TakeoverStep Step, long Records, string? Problem, Guid? BusinessId, Guid? SiteId);
