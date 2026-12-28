namespace Engine.Runtime.Security;

/// <summary>Gives random bytes that nobody can guess.</summary>
public interface ISecretSource
{
    /// <summary>Creates new random bytes.</summary>
    /// <param name="length">How many.</param>
    /// <returns>The bytes.</returns>
    byte[] Create(int length);
}
