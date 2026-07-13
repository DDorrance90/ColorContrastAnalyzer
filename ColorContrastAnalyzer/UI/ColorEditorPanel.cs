using System.Drawing;
using System.Windows.Forms;
using ColorContrastAnalyzer.Core;

namespace ColorContrastAnalyzer.UI;

/// <summary>
/// One color slot (foreground or background): swatch + hex + RGB + HSL fields, an
/// optional alpha slider, and an eyedropper button. Editing any representation updates
/// the others and raises <see cref="ColorChanged"/>. All fields stay in sync via a
/// re-entrancy guard so programmatic updates don't trigger feedback loops.
/// </summary>
internal sealed class ColorEditorPanel : Card
{
    private readonly EyedropperController _picker;
    private readonly ToolTip _tips = new();
    private bool _suppress;

    private readonly Button _swatch = new();
    private readonly TextBox _hex = new();
    private readonly NumericUpDown _r = NumUp(255);
    private readonly NumericUpDown _g = NumUp(255);
    private readonly NumericUpDown _b = NumUp(255);
    private readonly NumericUpDown _h = NumUp(359);
    private readonly NumericUpDown _s = NumUp(100);
    private readonly NumericUpDown _l = NumUp(100);
    private readonly TrackBar? _alpha;
    private readonly Label? _alphaLabel;
    private readonly Button _pick = new() { Text = "Pick from screen" };

    private Color _color = Color.Black;

    public event Action? ColorChanged;

    public Color Color
    {
        get => _color;
        set
        {
            _color = value;
            SyncFieldsFromColor();
            ColorChanged?.Invoke();
        }
    }

    public ColorEditorPanel(string title, bool withAlpha, EyedropperController picker)
    {
        _picker = picker;

        var titleLabel = new Label
        {
            Text = title,
            Font = Theme.SectionTitle,
            ForeColor = Theme.TextPrimary,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 10),
        };

        Theme.StyleButton(_pick, accent: true);
        Icons.SetButtonIcon(_pick, Icons.Pick);
        _pick.Anchor = AnchorStyles.Right;
        _pick.AccessibleName = $"Pick {title.ToLowerInvariant()} color from screen";
        _tips.SetToolTip(_pick, "Pick a color from the screen (Esc cancels, arrows nudge)");


        _swatch.Size = new Size(104, 104);
        _swatch.Anchor = AnchorStyles.None;
        _swatch.FlatStyle = FlatStyle.Flat;
        _swatch.FlatAppearance.BorderColor = Theme.SwatchBorder; // visible around white too
        _swatch.Cursor = Cursors.Hand;
        _swatch.Margin = new Padding(0, 0, 14, 0);
        _swatch.AccessibleName = $"{title} color swatch - activates the color dialog";
        _tips.SetToolTip(_swatch, "Click to choose a color");

        _hex.Font = Theme.Mono;
        _hex.Width = 118;
        _hex.CharacterCasing = CharacterCasing.Upper;
        _hex.MaxLength = 9;

        if (withAlpha)
        {
            _alpha = new TrackBar
            {
                Minimum = 0, Maximum = 100, Value = 100, TickStyle = TickStyle.None,
                Width = 190, BackColor = Theme.CardBack, AutoSize = false, Height = 26,
                Margin = new Padding(0, 0, 0, 0),
                AccessibleName = $"{title} opacity percent",
            };

            _alphaLabel = new Label
            {
                Text = "Opacity: 100%", AutoSize = false,
                Size = new Size(118, 26), TextAlign = ContentAlignment.MiddleLeft,
                Font = Theme.Small, ForeColor = Theme.TextMuted,
                Margin = new Padding(1, 0, 0, 0),
            };
        }

        var layout = new TableLayoutPanel
        {
            ColumnCount = 4,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(Card.Pad),
        };

        layout.Controls.Add(titleLabel, 0, 0);
        layout.SetColumnSpan(titleLabel, 2);
        layout.Controls.Add(_pick, 2, 0);
        layout.SetColumnSpan(_pick, 2);

        // Swatch spans the hex/RGB/HSL rows.
        layout.Controls.Add(_swatch, 0, 1);
        layout.SetRowSpan(_swatch, 3);

        var hexField = Field("Hex", _hex, title);
        layout.Controls.Add(hexField, 1, 1);
        layout.SetColumnSpan(hexField, 3);

        layout.Controls.Add(Field("R", _r, title), 1, 2);
        layout.Controls.Add(Field("G", _g, title), 2, 2);
        layout.Controls.Add(Field("B", _b, title), 3, 2);

        layout.Controls.Add(Field("H", _h, title), 1, 3);
        layout.Controls.Add(Field("S %", _s, title), 2, 3);
        layout.Controls.Add(Field("L %", _l, title), 3, 3);

        if (_alpha != null && _alphaLabel != null)
        {
            var alphaRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 4, 0, 0) };
            alphaRow.Controls.Add(_alphaLabel);
            alphaRow.Controls.Add(_alpha);
            layout.Controls.Add(alphaRow, 0, 4);
            layout.SetColumnSpan(alphaRow, 4);
        }

        Controls.Add(layout);
        Wire();
        SyncFieldsFromColor();
    }

    private static NumericUpDown NumUp(int max) => new()
    {
        Minimum = 0,
        Maximum = max,
        Width = 58,
        Font = Theme.Base,
    };

    /// <summary>A small muted label stacked above its input.</summary>
    private static Control Field(string label, Control field, string owner)
    {
        field.AccessibleName = $"{owner} {label}";
        var p = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.TopDown,
            Margin = new Padding(0, 0, 10, 8),
        };
        p.Controls.Add(new Label
        {
            Text = label, AutoSize = true,
            Font = Theme.Small, ForeColor = Theme.TextMuted,
            Margin = new Padding(1, 0, 0, 2),
        });
        field.Margin = new Padding(0);
        p.Controls.Add(field);
        return p;
    }

    private void Wire()
    {
        _hex.TextChanged += (_, _) => { if (!_suppress) CommitHexLive(); };
        _hex.Leave += (_, _) => { if (!_suppress) CommitHex(); };
        _hex.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter && !_suppress) { CommitHex(); e.SuppressKeyPress = true; } };

        _r.ValueChanged += (_, _) => { if (!_suppress) CommitRgb(); };
        _g.ValueChanged += (_, _) => { if (!_suppress) CommitRgb(); };
        _b.ValueChanged += (_, _) => { if (!_suppress) CommitRgb(); };

        _h.ValueChanged += (_, _) => { if (!_suppress) CommitHsl(); };
        _s.ValueChanged += (_, _) => { if (!_suppress) CommitHsl(); };
        _l.ValueChanged += (_, _) => { if (!_suppress) CommitHsl(); };

        if (_alpha != null)
            _alpha.ValueChanged += (_, _) => { if (!_suppress) CommitAlpha(); };

        _swatch.Click += (_, _) =>
        {
            using var dlg = new ColorDialog
            {
                Color = System.Drawing.Color.FromArgb(255, _color.R, _color.G, _color.B),
                FullOpen = true,
            };
            if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                Color = System.Drawing.Color.FromArgb(_color.A, dlg.Color.R, dlg.Color.G, dlg.Color.B);
        };

        _pick.Click += (_, _) =>
        {
            if (_picker.IsActive) return;
            Form? owner = FindForm();
            if (owner == null) return;
            int keepAlpha = _color.A;
            _picker.Start(owner, picked => Color = System.Drawing.Color.FromArgb(keepAlpha, picked.R, picked.G, picked.B));
        };
    }

    private void CommitHex()
    {
        if (ColorModels.TryParseHex(_hex.Text, out Color c))
            Color = System.Drawing.Color.FromArgb(_color.A, c.R, c.G, c.B);
        else
            SyncFieldsFromColor(); // revert bad input
    }

    /// <summary>
    /// Live-commit as the user types or pastes. Only applies the color when the
    /// text parses to a valid hex value; partial or invalid input is left alone
    /// so the field isn't reverted mid-edit. <see cref="CommitHex"/> (on
    /// Leave/Enter) still does the revert-and-normalize once editing finishes.
    /// </summary>
    private void CommitHexLive()
    {
        if (ColorModels.TryParseHex(_hex.Text, out Color c))
            Color = System.Drawing.Color.FromArgb(_color.A, c.R, c.G, c.B);
    }

    private void CommitRgb()
        => Color = System.Drawing.Color.FromArgb(_color.A, (int)_r.Value, (int)_g.Value, (int)_b.Value);

    private void CommitHsl()
    {
        Color c = ColorModels.FromHsl((double)_h.Value, (double)_s.Value / 100.0, (double)_l.Value / 100.0);
        _color = System.Drawing.Color.FromArgb(_color.A, c.R, c.G, c.B);
        SyncFieldsFromColor(skipHsl: true);
        ColorChanged?.Invoke();
    }

    private void CommitAlpha()
    {
        int a = (int)Math.Round((_alpha!.Value / 100.0) * 255);
        _color = System.Drawing.Color.FromArgb(a, _color.R, _color.G, _color.B);
        if (_alphaLabel != null)
            _alphaLabel.Text = $"Opacity: {_alpha.Value}%";
        ColorChanged?.Invoke();
    }

    /// <summary>
    /// Push <see cref="_color"/> into every field without re-triggering events.
    /// <paramref name="skipHsl"/> leaves the H/S/L fields untouched (used while the
    /// user is editing them, since RGB→HSL is lossy for grays).
    /// </summary>
    private void SyncFieldsFromColor(bool skipHsl = false)
    {
        _suppress = true;
        try
        {
            Color opaque = System.Drawing.Color.FromArgb(255, _color.R, _color.G, _color.B);
            _swatch.BackColor = opaque;
            _swatch.FlatAppearance.MouseOverBackColor = opaque;
            _swatch.FlatAppearance.MouseDownBackColor = opaque;
            _swatch.AccessibleDescription = ColorModels.ToHex(_color);

            // Don't rewrite the hex text while the user is editing it
            if (!_hex.Focused)
                _hex.Text = ColorModels.ToHex(_color);
            _r.Value = _color.R;
            _g.Value = _color.G;
            _b.Value = _color.B;

            if (!skipHsl)
            {
                var (h, s, l) = ColorModels.ToHsl(_color);
                _h.Value = (decimal)Math.Round(h);
                _s.Value = (decimal)Math.Round(s * 100);
                _l.Value = (decimal)Math.Round(l * 100);
            }

            if (_alpha != null && _alphaLabel != null)
            {
                int pct = (int)Math.Round(_color.A / 255.0 * 100);
                _alpha.Value = Math.Clamp(pct, 0, 100);
                _alphaLabel.Text = $"Opacity: {pct}%";
            }
        }
        finally
        {
            _suppress = false;
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tips.Dispose();
        base.Dispose(disposing);
    }
}
