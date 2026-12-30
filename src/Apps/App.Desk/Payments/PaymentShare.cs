using App.Desk.Parts;
using App.Desk.Words;
using Engine.Contracts.Sales;

namespace App.Desk.Payments;

/// <summary>One of several payments for a bill.</summary>
internal sealed class PaymentShare
{
    private readonly Action _changed;
    private bool _isFilling;
    private bool _isTyped;

    public PaymentShare(DeskWords words, int number, IEnumerable<PaymentMethod> methods, Action changed)
    {
        _changed = changed;
        Amount = new TextPart(words["pay.share", ("number", number)]) { IsLeftToRight = true, Longest = 15, Typed = Typed };
        Method = new ListPart(words["pay.share-method", ("number", number)]) { Shape = ListShape.Tabs, Moved = changed };
        Method.Fill(methods.Select(m => new Row(words[$"method.{m}"]) { Subject = m }));
    }

    public TextPart Amount { get; }

    public ListPart Method { get; }

    public PaymentMethod Chosen => (PaymentMethod)Method.Chosen!.Subject!;

    /// <summary>Whether nobody typed an amount, so it is a part of what is left.</summary>
    public bool IsOpen => !_isTyped;

    /// <summary>The amount, or null if what was typed is none.</summary>
    public decimal? Value => Amounts.Read(Amount.Text);

    public void Fill(decimal amount)
    {
        _isFilling = true;
        Amount.Text = Amounts.Write(amount);
        Amount.Mark();
        _isFilling = false;
    }

    /// <summary>What the customer said before. It can still be changed.</summary>
    public void Plan(Payment payment)
    {
        Method.Choose(r => r.Subject is PaymentMethod method && method == payment.Method);
        Amount.Text = Amounts.Write(payment.Amount);
    }

    private void Typed()
    {
        if (_isFilling) return;
        _isTyped = Amount.Trimmed.Length > 0;
        _changed();
    }
}
