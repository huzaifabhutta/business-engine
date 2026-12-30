using App.Printing;

namespace App.Desk.Payments;

/// <summary>A screen with a picture of what is printed.</summary>
public interface IPictureScreen
{
    /// <summary>The pages, or nothing while there is none.</summary>
    IReadOnlyList<DotImage> Picture { get; }
}
