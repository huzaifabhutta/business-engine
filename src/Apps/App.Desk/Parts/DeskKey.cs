namespace App.Desk.Parts;

/// <summary>The keys that do something. All others type text into the active field.</summary>
public enum DeskKey
{
    /// <summary>Opens what is chosen, or does the main action.</summary>
    Enter,

    /// <summary>Goes back.</summary>
    Escape,

    /// <summary>Goes to the next part of the screen.</summary>
    Tab,

    /// <summary>Goes to the part before. This is Shift and Tab.</summary>
    BackTab,

    /// <summary>One row up.</summary>
    Up,

    /// <summary>One row down.</summary>
    Down,

    /// <summary>To the one beside it.</summary>
    Left,

    /// <summary>To the one on the other side.</summary>
    Right,

    /// <summary>To the group before, such as another category.</summary>
    PageUp,

    /// <summary>To the next group.</summary>
    PageDown,

    /// <summary>Switches the chosen row on or off.</summary>
    Space,

    /// <summary>Takes away what is chosen.</summary>
    Delete,

    /// <summary>One more.</summary>
    Plus,

    /// <summary>One less.</summary>
    Minus,

    /// <summary>Control and G, for guests who wait. All function keys are taken, and this one works on every screen.</summary>
    ControlG,

    /// <summary>Control and D, for a discount, or for phones and tablets in the control panel.</summary>
    ControlD,

    /// <summary>Control and B, for the backup in the control panel.</summary>
    ControlB,

    /// <summary>Control and P, to print, or for the printers in the control panel.</summary>
    ControlP,

    /// <summary>Control and R, for reports.</summary>
    ControlR,

    /// <summary>Control and H, for help in the control panel.</summary>
    ControlH,

    /// <summary>Control and K, for customers.</summary>
    ControlK,

    /// <summary>Control and U, to charge a bill to an account.</summary>
    ControlU,

    /// <summary>Control and T, for the switch between real sales and the sandbox.</summary>
    ControlT,

    /// <summary>Control and M, for the list under the name of the person.</summary>
    ControlM,

    /// <summary>A function key.</summary>
    F1,

    /// <summary>A function key.</summary>
    F2,

    /// <summary>A function key.</summary>
    F3,

    /// <summary>A function key.</summary>
    F4,

    /// <summary>A function key.</summary>
    F5,

    /// <summary>A function key.</summary>
    F6,

    /// <summary>A function key.</summary>
    F7,

    /// <summary>A function key.</summary>
    F8,

    /// <summary>A function key.</summary>
    F9,

    /// <summary>A function key.</summary>
    F10,

    /// <summary>A function key.</summary>
    F11,

    /// <summary>A function key.</summary>
    F12,
}
