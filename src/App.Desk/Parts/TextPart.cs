namespace App.Desk.Parts;

/// <summary>A field to type into.</summary>
/// <param name="label">What it is called.</param>
/// <param name="text">What it holds at first.</param>
public class TextPart(string label, string text = "") : Part(label)
{
    private string _text = text;
    private bool _isShown = true;
    private bool _isMarked;

    /// <summary>What was typed.</summary>
    public string Text
    {
        get => _text;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _isMarked = false;
            if (Set(ref _text, value.Length > Longest ? value[..Longest] : value)) Typed?.Invoke();
        }
    }

    /// <summary>What it holds without the spaces around it.</summary>
    internal string Trimmed => _text.Trim();

    /// <summary>What helps to fill it in.</summary>
    public string? Hint { get; init; }

    /// <summary>The most letters it takes.</summary>
    public int Longest { get; init; } = 200;

    /// <summary>Whether nobody may see what is typed.</summary>
    public bool IsSecret { get; init; }

    /// <summary>Whether it always reads from left to right, such as an amount.</summary>
    public bool IsLeftToRight { get; init; }

    /// <summary>Whether it is shown now.</summary>
    public override bool IsShown => _isShown;

    /// <summary>Someone comes to this field. What they type takes the place of what is in it, as everywhere on Windows.</summary>
    internal void Mark() => _isMarked = true;

    /// <summary>Adds letters at the end, or in place of the old text if nobody typed yet.</summary>
    internal void Type(string letters) => Text = _isMarked ? letters : _text + letters;

    internal void Show(bool isShown) => Set(ref _isShown, isShown, nameof(IsShown));

    /// <summary>A list that the arrows and Enter work on while someone types here, such as what was found.</summary>
    internal ListPart? List { get; init; }

    internal override DeskStep? Press(DeskKey key) => key switch
    {
        // An empty field asks for nothing, so Enter takes nothing.
        DeskKey.Enter when _text.Length == 0 => null,
        DeskKey.Up or DeskKey.Down or DeskKey.Enter or DeskKey.PageUp or DeskKey.PageDown => List?.Press(key),
        _ => null,
    };

    /// <summary>Runs after each change.</summary>
    internal Action? Typed { get; set; }
}
