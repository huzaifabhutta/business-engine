using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using App.Desk.Control;
using App.Windows.Views;
using Brush = System.Windows.Media.Brush;
using DeskApp = App.Desk.Desk;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;

namespace App.Windows.Running;

/// <summary>The icon beside the clock. It shows how the server is, also while the window is hidden.</summary>
internal sealed class ServerIcon : IDisposable
{
    /// <summary>Windows cuts longer words off, or refuses them.</summary>
    private const int LongestText = 127;

    private const int Size = 32;
    private readonly DeskApp _desk;
    private readonly ServerSign _sign;
    private readonly NotifyIcon _icon = new();
    private readonly ContextMenuStrip _choices = new();
    private readonly ToolStripMenuItem _open = new();
    private readonly ToolStripMenuItem _code = new();
    private readonly ToolStripMenuItem _restart = new();

    /// <summary>One picture for each state. They live as long as the program.</summary>
    private readonly Dictionary<SignLevel, Icon> _pictures = Enum.GetValues<SignLevel>().ToDictionary(l => l, Draw);

    /// <summary>Shows it.</summary>
    /// <param name="desk">The app.</param>
    /// <param name="sign">How the server is.</param>
    /// <param name="open">Brings the window to the front.</param>
    public ServerIcon(DeskApp desk, ServerSign sign, Action open)
    {
        (_desk, _sign) = (desk, sign);
        _choices.Items.AddRange(_open, _code, _restart);
        _choices.Opening += (_, _) => Write();
        _open.Click += (_, _) => open();
        _code.Click += (_, _) =>
        {
            open();
            _desk.ShowControl();
        };
        _restart.Click += (_, _) =>
        {
            open();
            _desk.AskToRestart();
        };
        _icon.ContextMenuStrip = _choices;
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) open();
        };
        _sign.PropertyChanged += Change;
        Write();
        _icon.Visible = true;
    }

    /// <summary>Takes it away. Otherwise it would stay there until a mouse goes over it.</summary>
    public void Dispose()
    {
        _sign.PropertyChanged -= Change;
        _icon.Visible = false;
        _icon.Dispose();
        _choices.Dispose();
    }

    private void Change(object? sender, PropertyChangedEventArgs change) => Write();

    private void Write()
    {
        _icon.Icon = _pictures[_sign.Level];
        _icon.Text = _sign.Text.Length <= LongestText ? _sign.Text : _sign.Text[..LongestText];
        (_open.Text, _code.Text, _restart.Text) = (_sign.OpenLabel, _sign.CodeLabel, _sign.RestartLabel);
        _restart.Enabled = _sign.MayRestart;
        _choices.RightToLeft = _desk.IsRightToLeft ? RightToLeft.Yes : RightToLeft.No;
    }

    /// <summary>A coloured disc with a mark of its own for each state, for people who do not see the colours apart.</summary>
    private static Icon Draw(SignLevel level)
    {
        using var picture = new Bitmap(Size, Size);
        using (var canvas = Graphics.FromImage(picture))
        using (var fill = new SolidBrush(ToColor(level switch { SignLevel.Good => Look.Ready, SignLevel.Attention => Look.Wait, SignLevel.Stopped => Look.Late, _ => Look.SoftInk })))
        using (var pen = new Pen(ToColor(level == SignLevel.Attention ? Look.Ink : Look.OnDark), 4) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
        {
            canvas.SmoothingMode = SmoothingMode.AntiAlias;
            canvas.FillEllipse(fill, 1, 1, Size - 2, Size - 2);
            foreach (var line in FindMark(level)) canvas.DrawLines(pen, line);
        }

        return Icon.FromHandle(picture.GetHicon());
    }

    /// <summary>A tick, an exclamation mark, a cross, or a line for a moment in which nobody knows.</summary>
    private static Point[][] FindMark(SignLevel level) => level switch
    {
        SignLevel.Good => [[new(9, 17), new(14, 22), new(23, 11)]],
        SignLevel.Attention => [[new(16, 8), new(16, 17)], [new(16, 23), new(16, 24)]],
        SignLevel.Stopped => [[new(11, 11), new(21, 21)], [new(21, 11), new(11, 21)]],
        _ => [[new(10, 16), new(22, 16)]],
    };

    private static Color ToColor(Brush brush) => ((SolidColorBrush)brush).Color is var colour ? Color.FromArgb(colour.R, colour.G, colour.B) : default;
}
