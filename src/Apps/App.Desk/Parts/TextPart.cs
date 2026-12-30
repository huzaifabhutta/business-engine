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
            IsMarked = false;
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

    /// <summary>Whether a window shows large digits to press, and what was typed stands above them as a figure.</summary>
    public bool HasPad { get; init; }

    /// <summary>Whether it always reads from left to right, such as an amount.</summary>
    public bool IsLeftToRight { get; init; }

    /// <summary>Whether it is shown now.</summary>
    public override bool IsShown => _isShown && (!IsQuiet || IsActive || _text.Length > 0);

    /// <summary>Whether it is only shown once somebody types. Letters find it all the same.</summary>
    public bool IsQuiet { get; init; }

    /// <summary>Whether letters go here although no field is active.</summary>
    internal bool TakesLetters => _isShown;

    /// <summary>Whether what someone types takes the place of what is in it. A window shows the text as selected.</summary>
    public bool IsMarked
    {
        get => _isMarked;
        private set => Set(ref _isMarked, value);
    }

    /// <summary>Someone comes to this field, or it was filled in for them.</summary>
    internal void Mark() => IsMarked = true;

    /// <summary>Adds letters at the end, or in place of the old text if nobody typed yet.</summary>
    internal void Type(string letters) => Text = IsMarked ? letters : _text + letters;

    /// <summary>Takes the last letter away, or everything if nobody typed yet.</summary>
    internal void Erase() => Text = IsMarked || _text.Length == 0 ? string.Empty : _text[..^1];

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
