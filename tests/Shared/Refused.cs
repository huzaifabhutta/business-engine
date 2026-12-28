using Engine.Core.Refusals;

namespace Engine.TestSupport;

internal static class Refused
{
    /// <summary>Checks that an action is refused with this code, and returns the message.</summary>
    public static string With(string code, Action action)
    {
        var refusal = Assert.Throws<RefusedException>(action);
        Assert.Equal(code, refusal.Code);
        Assert.NotEmpty(refusal.Message);
        return refusal.Message;
    }
}
