using System.Windows.Input;
using App.Desk.Parts;

namespace App.Windows.Views;

/// <summary>What the keys of a keyboard mean for the app.</summary>
internal static class Keys
{
    private static readonly Dictionary<Key, DeskKey> All = new()
    {
        [Key.Enter] = DeskKey.Enter,
        [Key.Escape] = DeskKey.Escape,
        [Key.Tab] = DeskKey.Tab,
        [Key.Up] = DeskKey.Up,
        [Key.Down] = DeskKey.Down,
        [Key.Left] = DeskKey.Left,
        [Key.Right] = DeskKey.Right,
        [Key.PageUp] = DeskKey.PageUp,
        [Key.PageDown] = DeskKey.PageDown,
        [Key.Space] = DeskKey.Space,
        [Key.Delete] = DeskKey.Delete,
        [Key.Add] = DeskKey.Plus,
        [Key.OemPlus] = DeskKey.Plus,
        [Key.Subtract] = DeskKey.Minus,
        [Key.OemMinus] = DeskKey.Minus,
        [Key.F1] = DeskKey.F1,
        [Key.F2] = DeskKey.F2,
        [Key.F3] = DeskKey.F3,
        [Key.F4] = DeskKey.F4,
        [Key.F5] = DeskKey.F5,
        [Key.F6] = DeskKey.F6,
        [Key.F7] = DeskKey.F7,
        [Key.F8] = DeskKey.F8,
        [Key.F9] = DeskKey.F9,
        [Key.F10] = DeskKey.F10,
        [Key.F11] = DeskKey.F11,
        [Key.F12] = DeskKey.F12,
    };

    /// <summary>The meaning of a key, or null if it is ordinary typing or belongs to Windows.</summary>
    public static DeskKey? Find(Key key, ModifierKeys held)
    {
        if (key == Key.G && held == ModifierKeys.Control) return DeskKey.ControlG;
        if (key == Key.D && held == ModifierKeys.Control) return DeskKey.ControlD;
        if (key == Key.B && held == ModifierKeys.Control) return DeskKey.ControlB;
        if (key == Key.P && held == ModifierKeys.Control) return DeskKey.ControlP;
        if (key == Key.R && held == ModifierKeys.Control) return DeskKey.ControlR;
        if (key == Key.H && held == ModifierKeys.Control) return DeskKey.ControlH;
        if (key == Key.K && held == ModifierKeys.Control) return DeskKey.ControlK;
        if (key == Key.U && held == ModifierKeys.Control) return DeskKey.ControlU;
        if (key == Key.T && held == ModifierKeys.Control) return DeskKey.ControlT;
        if (key == Key.M && held == ModifierKeys.Control) return DeskKey.ControlM;
        if ((held & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) != 0) return null;
        if (key == Key.Tab && (held & ModifierKeys.Shift) != 0) return DeskKey.BackTab;
        return All.TryGetValue(key, out var found) ? found : null;
    }

    /// <summary>Whether a key goes on while someone holds it. Nobody pays twice because a finger rested on Enter.</summary>
    public static bool GoesOn(DeskKey key) =>
        key is DeskKey.Up or DeskKey.Down or DeskKey.Left or DeskKey.Right or DeskKey.PageUp or DeskKey.PageDown or DeskKey.Tab or DeskKey.BackTab or DeskKey.Plus or DeskKey.Minus;

    /// <summary>What a button shows for its key.</summary>
    public static string NameOf(DeskKey key) => key switch
    {
        DeskKey.Enter => "Enter ↵",
        DeskKey.Escape => "Esc",
        DeskKey.Delete => "Del",
        DeskKey.ControlG => "Ctrl G",
        DeskKey.ControlD => "Ctrl D",
        DeskKey.ControlB => "Ctrl B",
        DeskKey.ControlP => "Ctrl P",
        DeskKey.ControlR => "Ctrl R",
        DeskKey.ControlH => "Ctrl H",
        DeskKey.ControlK => "Ctrl K",
        DeskKey.ControlU => "Ctrl U",
        DeskKey.ControlT => "Ctrl T",
        DeskKey.ControlM => "Ctrl M",
        DeskKey.Plus => "+",
        DeskKey.Minus => "−",
        _ => $"{key}",
    };
}
