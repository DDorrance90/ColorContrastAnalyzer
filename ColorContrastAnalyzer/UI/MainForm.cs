using System.Drawing;
using System.Text;
using System.Windows.Forms;
using ColorContrastAnalyzer.Core;

namespace ColorContrastAnalyzer.UI;

/// <summary>Main window: two color cards, live WCAG results, and a preview.</summary>
internal sealed class MainForm : Form
{
    private readonly EyedropperController _picker = new();
    private readonly ColorEditorPanel _fg;
    private readonly ColorEditorPanel _bg;
    private readonly ToolTip _tips = new();

    // Header
    private readonly Panel _header = new()
    {
        Dock = DockStyle.Top,
        Height = 108,
        BackColor = Theme.HeaderBack,
        Padding = new Padding(20, 14, 20, 14),
    };
    private readonly Label _ratioLabel = new()
    {
        AutoSize = true,
        Font = Theme.RatioBig,
        ForeColor = Color.White,
        Margin = new Padding(0),
        AccessibleName = "Contrast ratio",
    };
    private readonly Label _summaryLabel = new()
    {
        AutoSize = true,
        Font = Theme.Base,
        ForeColor = Theme.HeaderMuted,
        Margin = new Padding(18, 26, 0, 0),
    };

    // Results
    private readonly PillBadge _aaNormal = new("AA · Normal text · ≥ 4.5");
    private readonly PillBadge _aaLarge = new("AA · Large text · ≥ 3.0");
    private readonly PillBadge _aaaNormal = new("AAA · Normal text · ≥ 7.0");
    private readonly PillBadge _aaaLarge = new("AAA · Large text · ≥ 4.5");
    private readonly PillBadge _nonText = new("Non-text / UI · ≥ 3.0");
    private readonly Label _pairLabel = new()
    {
        AutoSize = true,
        Font = new Font("Consolas", 9f),
        ForeColor = Theme.TextMuted,
        Margin = new Padding(1, 0, 0, 10),
    };
    private readonly Button _copy = new() { Text = "Copy report" };
    private readonly System.Windows.Forms.Timer _copyRevert = new() { Interval = 1400 };

    // Referenced by the OnShown layout-polish pass (equal heights, aligned edges).
    private readonly Button _swap = new() { AccessibleName = "Swap foreground and background colors" };
    private FlowLayoutPanel _colorRow = null!;
    private FlowLayoutPanel _lowerRow = null!;
    private Card _resultsCard = null!;
    private Card _previewCard = null!;
    private Panel _previewBorder = null!;

    // Preview
    private readonly Panel _preview = new()
    {
        Size = new Size(400, 132),
        BorderStyle = BorderStyle.None, // soft 1px border comes from _previewBorder
        Dock = DockStyle.Fill,
        Margin = new Padding(0),
    };
    private readonly Label _previewNormal = new()
    {
        Text = "Normal text - 12 pt. The quick brown fox.",
        AutoSize = true,
        Font = new Font("Segoe UI", 12f),
        Location = new Point(14, 16),
        BackColor = Color.Transparent,
    };
    private readonly Label _previewLarge = new()
    {
        Text = "Large text - 18 pt",
        AutoSize = true,
        Font = new Font("Segoe UI", 18f),
        Location = new Point(14, 60),
        BackColor = Color.Transparent,
    };

    private readonly FlowLayoutPanel _root = new()
    {
        Dock = DockStyle.Fill,
        AutoScroll = true,
        WrapContents = false,
        FlowDirection = FlowDirection.TopDown,
        Padding = new Padding(16, 16, 4, 4),
    };

    public MainForm()
    {
        Text = "WCAG Color Contrast Analyzer";
        Font = Theme.Base;
        BackColor = Theme.WindowBack;
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterScreen;

        // Window/taskbar icon: reuse the icon embedded in the executable.
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
        catch { /* e.g. running from a context with no associated icon */ }

        _fg = new ColorEditorPanel("Foreground", withAlpha: true, _picker) { Color = Color.Black };
        _bg = new ColorEditorPanel("Background", withAlpha: false, _picker) { Color = Color.White };
        _fg.ColorChanged += Recalculate;
        _bg.ColorChanged += Recalculate;

        BuildHeader();
        _root.Controls.Add(BuildColorRow());
        _root.Controls.Add(BuildLowerRow());

        Controls.Add(_root);
        Controls.Add(_header); // added last so it docks first (top), root fills the rest

        _copyRevert.Tick += (_, _) =>
        {
            _copy.Text = "Copy report";
            _copy.Image = Icons.Get(Icons.Copy, 14, _copy.DeviceDpi);
            _copyRevert.Stop();
        };

        Recalculate();
    }

    private void BuildHeader()
    {
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        flow.Controls.Add(new Label
        {
            Text = "WCAG COLOR CONTRAST ANALYZER",
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 8.5f),
            ForeColor = Theme.HeaderMuted,
            Margin = new Padding(1, 0, 0, 2),
        });

        var ratioRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        ratioRow.Controls.Add(_ratioLabel);
        ratioRow.Controls.Add(_summaryLabel);
        flow.Controls.Add(ratioRow);
        _header.Controls.Add(flow);
    }

    private Control BuildColorRow()
    {
        Theme.StyleButton(_swap);
        _swap.AutoSize = false;
        _swap.Size = new Size(48, 48);
        _swap.Padding = Padding.Empty;
        Icons.SetButtonIcon(_swap, Icons.Swap, 24);
        _swap.Margin = new Padding(2, 104, 14, 0); // recentered in OnShown
        _swap.Click += (_, _) => SwapColors();
        _tips.SetToolTip(_swap, "Swap foreground and background");

        _colorRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        _colorRow.Controls.Add(_fg);
        _colorRow.Controls.Add(_swap);
        _colorRow.Controls.Add(_bg);
        return _colorRow;
    }

    private Control BuildLowerRow()
    {
        // Results card. A two-column table lets the Copy button sit flush right in the
        // card (the percent column absorbs the leftover width) instead of crowding the
        // title; the badge grid spanning both columns defines the card's width.
        _resultsCard = new Card();
        var resultsLayout = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(Card.Pad) };
        resultsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        resultsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

        var resultsTitle = new Label
        {
            Text = "WCAG 2.1 results",
            Font = Theme.SectionTitle,
            ForeColor = Theme.TextPrimary,
            AutoSize = true,
            Anchor = AnchorStyles.Left, // vertically centered against the button
            Margin = new Padding(0, 0, 16, 0),
        };

        // Quiet "ghost" button: icon + muted text, no border, hover tint only.
        Theme.StyleButton(_copy);
        _copy.FlatAppearance.BorderSize = 0;
        _copy.ForeColor = Theme.TextMuted;
        Icons.SetButtonIcon(_copy, Icons.Copy, 14);
        _copy.Anchor = AnchorStyles.Right;
        _copy.Margin = new Padding(0);
        _copy.Click += (_, _) => CopyReport();
        _tips.SetToolTip(_copy, "Copy a plain-text report to the clipboard");

        resultsLayout.Controls.Add(resultsTitle, 0, 0);
        resultsLayout.Controls.Add(_copy, 1, 0);
        resultsLayout.Controls.Add(_pairLabel, 0, 1);
        resultsLayout.SetColumnSpan(_pairLabel, 2);

        var grid = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0, 4, 0, 0) };
        grid.Controls.Add(_aaNormal, 0, 0);
        grid.Controls.Add(_aaaNormal, 1, 0);
        grid.Controls.Add(_aaLarge, 0, 1);
        grid.Controls.Add(_aaaLarge, 1, 1);
        grid.Controls.Add(_nonText, 0, 2);
        resultsLayout.Controls.Add(grid, 0, 2);
        resultsLayout.SetColumnSpan(grid, 2);
        _resultsCard.Controls.Add(resultsLayout);


        _previewCard = new Card();
        var previewFlow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, FlowDirection = FlowDirection.TopDown, Padding = new Padding(Card.Pad) };
        previewFlow.Controls.Add(new Label
        {
            Text = "Preview",
            Font = Theme.SectionTitle,
            ForeColor = Theme.TextPrimary,
            AutoSize = true,
            Margin = new Padding(0, 2, 0, 10),
        });
        _previewBorder = new Panel
        {
            Size = new Size(_preview.Width + 2, _preview.Height + 2),
            Padding = new Padding(1),
            BackColor = Theme.CardBorder,
            Margin = new Padding(0),
        };
        _preview.Controls.Add(_previewNormal);
        _preview.Controls.Add(_previewLarge);
        _previewBorder.Controls.Add(_preview);
        previewFlow.Controls.Add(_previewBorder);
        _previewCard.Controls.Add(previewFlow);

        _lowerRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
        _lowerRow.Controls.Add(_resultsCard);
        _lowerRow.Controls.Add(_previewCard);
        return _lowerRow;
    }

    private void SwapColors()
    {
        Color fg = _fg.Color;
        Color bg = _bg.Color;
        _fg.Color = Color.FromArgb(fg.A, bg.R, bg.G, bg.B); // keep FG's opacity setting
        _bg.Color = Color.FromArgb(255, fg.R, fg.G, fg.B);  // background is always opaque
    }

    private void Recalculate()
    {
        Color fg = _fg.Color;
        Color bg = _bg.Color;
        Color bgOpaque = Color.FromArgb(255, bg.R, bg.G, bg.B);
        Color fgSeen = fg.A == 255 ? fg : ContrastMath.Blend(fg, bgOpaque);

        double ratio = ContrastMath.ContrastRatioBlended(fg, bg);
        ContrastResult r = ContrastMath.Evaluate(ratio);

        _ratioLabel.Text = $"{ratio:0.00} : 1";
        _ratioLabel.ForeColor =
            r.AaNormalPass ? Theme.RatioPass :
            r.AaLargePass ? Theme.RatioWarn :
            Theme.RatioFail;
        _summaryLabel.Text =
            r.AaaNormalPass ? "Passes AAA for all text sizes" :
            r.AaNormalPass ? "Passes AA for all text · AAA for large text only" :
            r.AaLargePass ? "Passes only for large text and UI components" :
            "Fails all WCAG contrast requirements";

        _pairLabel.Text = fg.A == 255
            ? $"{ColorModels.ToHex(fg)} on {ColorModels.ToHex(bgOpaque)}"
            : $"{ColorModels.ToHex(fg)} @ {Math.Round(fg.A / 255.0 * 100)}% → {ColorModels.ToHex(fgSeen)} on {ColorModels.ToHex(bgOpaque)}";

        _aaNormal.Pass = r.AaNormalPass;
        _aaLarge.Pass = r.AaLargePass;
        _aaaNormal.Pass = r.AaaNormalPass;
        _aaaLarge.Pass = r.AaaLargePass;
        _nonText.Pass = r.NonTextPass;

        _preview.BackColor = bgOpaque;
        _previewNormal.ForeColor = fgSeen;
        _previewLarge.ForeColor = fgSeen;
    }

    private void CopyReport()
    {
        Color fg = _fg.Color;
        Color bg = _bg.Color;
        Color bgOpaque = Color.FromArgb(255, bg.R, bg.G, bg.B);
        Color fgSeen = fg.A == 255 ? fg : ContrastMath.Blend(fg, bgOpaque);
        double ratio = ContrastMath.ContrastRatioBlended(fg, bg);
        ContrastResult r = ContrastMath.Evaluate(ratio);

        var sb = new StringBuilder();
        sb.AppendLine("WCAG 2.1 contrast report");
        sb.AppendLine($"Foreground: {ColorModels.ToHex(fg)}" +
            (fg.A == 255 ? "" : $" at {Math.Round(fg.A / 255.0 * 100)}% opacity (effective {ColorModels.ToHex(fgSeen)})"));
        sb.AppendLine($"Background: {ColorModels.ToHex(bgOpaque)}");
        sb.AppendLine($"Contrast ratio: {ratio:0.00}:1");
        sb.AppendLine($"AA  · Normal text (>= 4.5): {(r.AaNormalPass ? "Pass" : "Fail")}");
        sb.AppendLine($"AA  · Large text  (>= 3.0): {(r.AaLargePass ? "Pass" : "Fail")}");
        sb.AppendLine($"AAA · Normal text (>= 7.0): {(r.AaaNormalPass ? "Pass" : "Fail")}");
        sb.AppendLine($"AAA · Large text  (>= 4.5): {(r.AaaLargePass ? "Pass" : "Fail")}");
        sb.AppendLine($"Non-text / UI     (>= 3.0): {(r.NonTextPass ? "Pass" : "Fail")}");

        try
        {
            Clipboard.SetText(sb.ToString());
            _copy.Text = "Copied";
            _copy.Image = Icons.Get(Icons.Check, 14, _copy.DeviceDpi);
            _copyRevert.Start();
        }
        catch
        {
            // Clipboard can be transiently locked by another process; ignore.
        }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _root.PerformLayout();

        // ---- Layout polish (uses real, DPI-scaled sizes, so it adapts anywhere) ----

        // 1. Foreground/Background cards: equal height, swap button vertically centered
        //    between them.
        int cardH = Math.Max(_fg.Height, _bg.Height);
        _fg.MinimumSize = new Size(_fg.Width, cardH);
        _bg.MinimumSize = new Size(_bg.Width, cardH);
        _swap.Margin = new Padding(_swap.Margin.Left, Math.Max(0, (cardH - _swap.Height) / 2),
            _swap.Margin.Right, 0);
        _root.PerformLayout();

        // 2. Results/Preview cards: equal height. If Results is taller, grow the preview
        //    box itself (more useful sample area); otherwise pad the Results card.
        int hDelta = _resultsCard.Height - _previewCard.Height;
        if (hDelta > 0)
            _previewBorder.Height += hDelta;
        else if (hDelta < 0)
            _resultsCard.MinimumSize = new Size(_resultsCard.Width, _previewCard.Height);
        _root.PerformLayout();

        // 3. Align the right edges of the two rows so the window reads as one block:
        //    shrink the preview box toward a floor, then widen the gap between the
        //    color cards for any remainder (or stretch the preview if the top is wider).
        int delta = _lowerRow.Width - _colorRow.Width;
        if (delta > 0)
        {
            int shrink = Math.Min(delta, _previewBorder.Width - LogicalToDeviceUnits(340));
            if (shrink > 0) { _previewBorder.Width -= shrink; delta -= shrink; }
            if (delta > 0)
                _swap.Margin = new Padding(_swap.Margin.Left + delta / 2, _swap.Margin.Top,
                    _swap.Margin.Right + (delta - delta / 2), 0);
        }
        else if (delta < 0)
        {
            _previewBorder.Width += -delta;
        }
        _root.PerformLayout();

        // ---- Size the window to fit the polished content, clamped to the monitor ----
        Size pref = _root.PreferredSize;
        Rectangle wa = Screen.FromControl(this).WorkingArea;
        ClientSize = new Size(
            Math.Min(pref.Width + 16, wa.Width - 32),
            Math.Min(_header.Height + pref.Height + 16, wa.Height - 64));
        MinimumSize = Size;
        CenterToScreen();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _picker.Dispose();
        _tips.Dispose();
        _copyRevert.Dispose();
        base.OnFormClosed(e);
    }
}
