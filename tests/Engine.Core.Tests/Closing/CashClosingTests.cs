using Engine.Core.Amounts;
using Engine.Core.Closing;

namespace Engine.Core.Tests.Closing;

public sealed class CashClosingTests
{
    private static readonly Guid Drawer = new("00000000-0000-0000-0000-000000000001");
    private static readonly Guid Person = new("00000000-0000-0000-0000-000000000002");

    // The figures of specification section 7, and someone who collected 12,000 outside the site.
    private static readonly CashMovement[] Movements =
    [
        Move(Drawer, CashMovementKind.OpeningFloat, 5_000), Move(Drawer, CashMovementKind.Sale, 40_000),
        Move(Drawer, CashMovementKind.Refund, 1_000), Move(Drawer, CashMovementKind.PaidIn, 0),
        Move(Drawer, CashMovementKind.PaidOut, 2_500), Move(Person, CashMovementKind.Sale, 12_000),
    ];

    [Fact]
    [Trait("Requirement", "CAL-12")]
    public void Specification_example_is_500_short()
    {
        var closing = CashClosing.Close(Drawer, Movements, new Money(41_000));

        Assert.Equal(Drawer, closing.HolderId);
        Assert.Equal(new Money(41_500), closing.Expected);
        Assert.Equal(new Money(41_000), closing.Counted);
        Assert.Equal(new Money(-500), closing.Difference);
    }

    [Fact]
    [Trait("Requirement", "CAL-12")]
    public void Every_holder_is_closed_separately() =>
        Assert.Equal(new Money(-1_000), CashClosing.Close(Person, Movements, new Money(11_000)).Difference);

    [Fact]
    public void Too_much_cash_and_no_movements_are_shown_as_they_are()
    {
        Assert.Equal(new Money(20), CashClosing.Close(Drawer, Movements, new Money(41_520)).Difference);
        Assert.Equal(Money.Zero, CashClosing.Close(Drawer, [], Money.Zero).Difference);
    }

    [Fact]
    public void Negative_amounts_are_refused()
    {
        Refused.With("closing.count-invalid", () => CashClosing.Close(Drawer, Movements, new Money(-1)));
        Refused.With(
            "closing.movement-invalid", () => CashClosing.Close(Drawer, [Move(Drawer, CashMovementKind.PaidIn, -1)], Money.Zero));
    }

    private static CashMovement Move(Guid holder, CashMovementKind kind, decimal amount) => new(holder, kind, new Money(amount));
}
