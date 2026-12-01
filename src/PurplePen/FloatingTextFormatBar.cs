using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using PurplePen.Graphics2D;
using PurplePen.MapModel;

namespace PurplePen
{
    internal sealed class FormatChangeRequest
    {
        public string FontName;
        public float? FontSizePt;
        public bool? Bold;
        public bool? Italic;
        public SpecialColor Color;
        public TextSymDefHorizAlignment? Alignment;
        public float? OutlineWidth;
    }

    internal sealed class FloatingTextFormatBar : Panel
    {
        private static readonly float[] PresetSizesPt = { 6F, 7F, 8F, 9F, 10F, 11F, 12F, 14F, 16F, 18F, 20F, 24F, 28F, 36F, 48F, 72F };

        private readonly ComboBox fontCombo;
        private readonly ComboBox sizeCombo;
        private readonly Label ptLabel;
        private readonly Button sizeUpBtn;
        private readonly Button sizeDownBtn;
        private readonly CheckBox boldCheck;
        private readonly CheckBox italicCheck;
        private readonly Button colorBtn;
        private readonly Button alignLeftBtn;
        private readonly Button alignCenterBtn;
        private readonly Button alignRightBtn;
        private readonly CheckBox outlineCheck;
        private readonly Button outlineDropBtn;
        private readonly Button macroBtn;
        private readonly ToolTip tip;

        private bool suppressEvents;
        private bool isEditMode;
        private float currentSizePt = 14F;
        private SpecialColor currentColor = SpecialColor.UpperPurple;
        private float currentOutlineWidth = 0F;
        private float lastNonZeroOutlineWidth = 0.35F;
        private CmykColor defaultPurple = CmykColor.FromCmyk(0, 1, 0, 0);
        private CmykColor lowerPurple = CmykColor.FromCmyk(0, 1, 0, 0);

        public event Action<FormatChangeRequest> FormatChanged;
        public event Action<string> MacroInserted;
        public event Action RequestRefocus;

        private float DpiScale => DeviceDpi > 0 ? DeviceDpi / 96F : 1F;
        private int S(int logicalPx) => (int)Math.Round(logicalPx * DpiScale);

        private static string L(string zhCn, string zhTw, string en)
        {
            string name = CultureInfo.CurrentUICulture.Name;
            if (name.StartsWith("zh-TW", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("zh-HK", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("zh-MO", StringComparison.OrdinalIgnoreCase))
                return zhTw;
            if (name.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
                return zhCn;
            return en;
        }

        public FloatingTextFormatBar()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            BackColor = Color.White;
            ForeColor = XPenTheme.Ink;
            Visible = false;
            TabStop = false;
            tip = new ToolTip();

            Font barFont = new Font("Microsoft YaHei UI", 9F);
            Font = barFont;

            fontCombo = new ComboBox {
                DropDownStyle = ComboBoxStyle.DropDown,
                AutoCompleteMode = AutoCompleteMode.SuggestAppend,
                AutoCompleteSource = AutoCompleteSource.ListItems,
                FlatStyle = FlatStyle.Flat,
                Font = barFont
            };
            fontCombo.Items.AddRange(FontFamily.Families.Select(f => f.Name).OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).Cast<object>().ToArray());
            fontCombo.SelectionChangeCommitted += (s, e) => { CommitFontFromCombo(true); };
            fontCombo.KeyDown += (s, e) => {
                if (e.KeyCode == Keys.Enter) {
                    e.SuppressKeyPress = true;
                    CommitFontFromCombo(true);
                }
            };
            fontCombo.Leave += (s, e) => CommitFontFromCombo(false);

            sizeCombo = new ComboBox {
                DropDownStyle = ComboBoxStyle.DropDown,
                FlatStyle = FlatStyle.Flat,
                Font = barFont
            };
            foreach (float sz in PresetSizesPt)
                sizeCombo.Items.Add(sz.ToString("0.#", CultureInfo.CurrentCulture));
            sizeCombo.SelectionChangeCommitted += (s, e) => {
                BeginInvoke((Action)(() => CommitSizeFromCombo(true)));
            };
            sizeCombo.KeyDown += (s, e) => {
                if (e.KeyCode == Keys.Enter) {
                    e.SuppressKeyPress = true;
                    CommitSizeFromCombo(true);
                }
            };
            sizeCombo.Leave += (s, e) => CommitSizeFromCombo(false);

            ptLabel = new Label {
                Text = "pt",
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = XPenTheme.Muted,
                Font = new Font("Microsoft YaHei UI", 8.5F)
            };

            sizeUpBtn = MakeToolButton("", L("增大字号", "放大字級", "Increase Font Size"));
            sizeUpBtn.Paint += (s, e) => DrawFontSizeIcon(e.Graphics, sizeUpBtn.ClientRectangle, true);
            sizeUpBtn.Click += (s, e) => { StepFontSize(1); RequestRefocus?.Invoke(); };

            sizeDownBtn = MakeToolButton("", L("减小字号", "縮小字級", "Decrease Font Size"));
            sizeDownBtn.Paint += (s, e) => DrawFontSizeIcon(e.Graphics, sizeDownBtn.ClientRectangle, false);
            sizeDownBtn.Click += (s, e) => { StepFontSize(-1); RequestRefocus?.Invoke(); };

            boldCheck = MakeToggleCheck("B", FontStyle.Bold, L("加粗 (Ctrl+B)", "粗體 (Ctrl+B)", "Bold (Ctrl+B)"));
            boldCheck.Click += (s, e) => {
                if (!suppressEvents)
                    FormatChanged?.Invoke(new FormatChangeRequest { Bold = boldCheck.Checked });
                RequestRefocus?.Invoke();
            };

            italicCheck = MakeToggleCheck("", FontStyle.Italic, L("斜体 (Ctrl+I)", "斜體 (Ctrl+I)", "Italic (Ctrl+I)"));
            italicCheck.Paint += (s, e) => DrawItalicIcon(e.Graphics, italicCheck.ClientRectangle);
            italicCheck.Click += (s, e) => {
                if (!suppressEvents)
                    FormatChanged?.Invoke(new FormatChangeRequest { Italic = italicCheck.Checked });
                RequestRefocus?.Invoke();
            };

            colorBtn = MakeToolButton("", L("文字颜色", "文字色彩", "Text Color"));
            colorBtn.Paint += ColorBtn_Paint;
            colorBtn.Click += ColorBtn_Click;

            alignLeftBtn = MakeAlignButton(TextSymDefHorizAlignment.Left, L("左对齐", "靠左對齊", "Align Left"));
            alignCenterBtn = MakeAlignButton(TextSymDefHorizAlignment.Center, L("居中对齐", "置中對齊", "Align Center"));
            alignRightBtn = MakeAlignButton(TextSymDefHorizAlignment.Right, L("右对齐", "靠右對齊", "Align Right"));

            outlineCheck = new CheckBox {
                Appearance = Appearance.Button,
                Text = L("白边", "白邊", "Halo"),
                FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleCenter,
                TabStop = false,
                Font = barFont
            };
            outlineCheck.FlatAppearance.BorderSize = 1;
            outlineCheck.FlatAppearance.BorderColor = XPenTheme.Line;
            outlineCheck.FlatAppearance.CheckedBackColor = XPenTheme.PenSoft;
            outlineCheck.FlatAppearance.MouseOverBackColor = XPenTheme.PenSoft;
            tip.SetToolTip(outlineCheck, L("切换文字白边", "切換文字白邊", "Toggle White Outline"));
            outlineCheck.Click += (s, e) => {
                if (!suppressEvents) {
                    float w = outlineCheck.Checked ? Math.Max(0.15F, lastNonZeroOutlineWidth) : 0F;
                    if (w > 0) lastNonZeroOutlineWidth = w;
                    currentOutlineWidth = w;
                    FormatChanged?.Invoke(new FormatChangeRequest { OutlineWidth = w });
                }
                RequestRefocus?.Invoke();
            };

            outlineDropBtn = MakeToolButton("▾", L("白边粗细", "白邊寬度", "Outline Width"));
            outlineDropBtn.Click += OutlineDropBtn_Click;

            macroBtn = MakeToolButton("{}", L("插入动态字段/宏", "插入動態欄位/巨集", "Insert Macro"));
            macroBtn.Click += MacroBtn_Click;

            Controls.AddRange(new Control[] {
                fontCombo, sizeCombo, ptLabel, sizeUpBtn, sizeDownBtn,
                boldCheck, italicCheck, colorBtn,
                alignLeftBtn, alignCenterBtn, alignRightBtn,
                outlineCheck, outlineDropBtn, macroBtn
            });

            LayoutControls();
        }

        private Button MakeToolButton(string text, string tooltip)
        {
            var btn = new Button {
                Text = text,
                FlatStyle = FlatStyle.Flat,
                TabStop = false,
                BackColor = Color.White,
                ForeColor = XPenTheme.Ink,
                TextAlign = ContentAlignment.MiddleCenter,
                Padding = Padding.Empty
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = Color.White;
            btn.FlatAppearance.MouseOverBackColor = XPenTheme.PenSoft;
            tip.SetToolTip(btn, tooltip);
            return btn;
        }

        private CheckBox MakeToggleCheck(string text, FontStyle style, string tooltip)
        {
            var chk = new CheckBox {
                Appearance = Appearance.Button,
                Text = text,
                FlatStyle = FlatStyle.Flat,
                TabStop = false,
                BackColor = Color.White,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 9.5F, style)
            };
            chk.FlatAppearance.BorderSize = 1;
            chk.FlatAppearance.BorderColor = Color.White;
            chk.FlatAppearance.CheckedBackColor = XPenTheme.PenSoft;
            chk.FlatAppearance.MouseOverBackColor = XPenTheme.PenSoft;
            tip.SetToolTip(chk, tooltip);
            return chk;
        }

        private Button MakeAlignButton(TextSymDefHorizAlignment align, string tooltip)
        {
            var btn = MakeToolButton("", tooltip);
            btn.Tag = align;
            btn.Paint += (s, e) => DrawAlignIcon(e.Graphics, btn.ClientRectangle, align);
            btn.Click += (s, e) => {
                if (!suppressEvents)
                    FormatChanged?.Invoke(new FormatChangeRequest { Alignment = align });
                RequestRefocus?.Invoke();
            };
            return btn;
        }

        private void LayoutControls()
        {
            int padX = S(6);
            int padY = S(5);
            int h = S(24);
            int gap = S(3);
            int x = padX;

            fontCombo.SetBounds(x, padY, S(132), h); x += fontCombo.Width + gap;
            sizeCombo.SetBounds(x, padY, S(50), h); x += sizeCombo.Width + S(2);
            ptLabel.SetBounds(x, padY, S(22), h); x += ptLabel.Width + gap;
            sizeUpBtn.SetBounds(x, padY, S(26), h); x += sizeUpBtn.Width + S(2);
            sizeDownBtn.SetBounds(x, padY, S(26), h); x += sizeDownBtn.Width + S(6);

            boldCheck.SetBounds(x, padY, S(24), h); x += boldCheck.Width + S(2);
            italicCheck.SetBounds(x, padY, S(24), h); x += italicCheck.Width + S(2);
            colorBtn.SetBounds(x, padY, S(28), h); x += colorBtn.Width + S(6);

            alignLeftBtn.SetBounds(x, padY, S(24), h); x += alignLeftBtn.Width + S(2);
            alignCenterBtn.SetBounds(x, padY, S(24), h); x += alignCenterBtn.Width + S(2);
            alignRightBtn.SetBounds(x, padY, S(24), h); x += alignRightBtn.Width + S(6);

            outlineCheck.SetBounds(x, padY, S(60), h); x += outlineCheck.Width + S(1);
            outlineDropBtn.SetBounds(x, padY, S(16), h); x += outlineDropBtn.Width + S(4);

            macroBtn.SetBounds(x, padY, S(26), h); x += macroBtn.Width + padX;

            Size = new Size(x, h + padY * 2);
        }

        protected override void OnDpiChangedAfterParent(EventArgs e)
        {
            base.OnDpiChangedAfterParent(e);
            LayoutControls();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen border = new Pen(XPenTheme.Line, 1))
                e.Graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
        }

        public void SetThemePurples(CmykColor upper, CmykColor lower)
        {
            if (upper != null) defaultPurple = upper;
            if (lower != null) lowerPurple = lower;
            colorBtn.Invalidate();
        }

        public void UpdateState(bool editMode, string fontName, float? fontSizePt, bool bold, bool italic, SpecialColor color, TextSymDefHorizAlignment align, float outlineWidth)
        {
            isEditMode = editMode;
            suppressEvents = true;
            try {
                if (string.IsNullOrEmpty(fontName)) {
                    fontCombo.SelectedIndex = -1;
                    fontCombo.Text = "";
                }
                else {
                    int idx = fontCombo.FindStringExact(fontName);
                    if (idx >= 0) fontCombo.SelectedIndex = idx;
                    else fontCombo.Text = fontName;
                }

                if (fontSizePt.HasValue && fontSizePt.Value > 0) {
                    currentSizePt = fontSizePt.Value;
                    sizeCombo.Text = fontSizePt.Value.ToString("0.#", CultureInfo.CurrentCulture);
                }
                else {
                    sizeCombo.SelectedIndex = -1;
                    sizeCombo.Text = "";
                }

                boldCheck.Checked = bold;
                italicCheck.Checked = italic;

                currentColor = color;
                colorBtn.Invalidate();

                StyleAlignButton(alignLeftBtn, align == TextSymDefHorizAlignment.Left);
                StyleAlignButton(alignCenterBtn, align == TextSymDefHorizAlignment.Center);
                StyleAlignButton(alignRightBtn, align == TextSymDefHorizAlignment.Right);

                currentOutlineWidth = outlineWidth;
                if (outlineWidth > 0)
                    lastNonZeroOutlineWidth = outlineWidth;
                outlineCheck.Checked = outlineWidth > 0;
                outlineCheck.Text = outlineWidth > 0
                    ? string.Format(CultureInfo.CurrentCulture, "{0} {1:0.##}", L("白边", "白邊", "Halo"), outlineWidth)
                    : L("白边", "白邊", "Halo");

                macroBtn.Visible = editMode;
                macroBtn.Enabled = editMode;
            }
            finally {
                suppressEvents = false;
            }
        }

        private void StyleAlignButton(Button btn, bool active)
        {
            btn.BackColor = active ? XPenTheme.PenSoft : Color.White;
            btn.FlatAppearance.BorderColor = active ? XPenTheme.Pen : Color.White;
        }

        public void UpdatePosition(Rectangle boxPixelRect, Rectangle containerClientRect)
        {
            int gap = S(8);
            int margin = S(4);
            int left = boxPixelRect.Left + (boxPixelRect.Width - Width) / 2;
            left = Math.Max(containerClientRect.Left + margin, Math.Min(left, containerClientRect.Right - Width - margin));

            int top = boxPixelRect.Top - Height - gap;
            if (top < containerClientRect.Top + margin)
                top = boxPixelRect.Bottom + gap;
            top = Math.Max(containerClientRect.Top + margin, Math.Min(top, containerClientRect.Bottom - Height - margin));

            Location = new Point(left, top);
        }

        private void CommitFontFromCombo(bool refocus)
        {
            if (suppressEvents) return;
            string candidate = fontCombo.SelectedItem as string ?? fontCombo.Text?.Trim();
            if (!string.IsNullOrEmpty(candidate) && MapUtil.TextMetricsProvider.TextFaceIsInstalled(candidate)) {
                FormatChanged?.Invoke(new FormatChangeRequest { FontName = candidate });
            }
            if (refocus && isEditMode)
                RequestRefocus?.Invoke();
        }

        private void CommitSizeFromCombo(bool refocus)
        {
            if (suppressEvents) return;
            string raw = (sizeCombo.SelectedItem as string ?? sizeCombo.Text ?? "").Trim();
            if (raw.EndsWith("pt", StringComparison.OrdinalIgnoreCase))
                raw = raw.Substring(0, raw.Length - 2).Trim();
            if (float.TryParse(raw, NumberStyles.Float, CultureInfo.CurrentCulture, out float pt) ||
                float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out pt)) {
                if (pt >= 2F && pt <= 500F) {
                    currentSizePt = pt;
                    FormatChanged?.Invoke(new FormatChangeRequest { FontSizePt = pt });
                }
            }
            if (refocus && isEditMode)
                RequestRefocus?.Invoke();
        }

        private void StepFontSize(int dir)
        {
            float target = currentSizePt;
            if (dir > 0) {
                float? next = PresetSizesPt.FirstOrDefault(p => p > currentSizePt + 0.2F);
                target = (next.HasValue && next.Value > 0) ? next.Value : Math.Min(500F, currentSizePt + 2F);
            }
            else {
                float prev = PresetSizesPt.LastOrDefault(p => p < currentSizePt - 0.2F);
                target = prev > 0 ? prev : Math.Max(2F, currentSizePt - 2F);
            }
            currentSizePt = target;
            FormatChanged?.Invoke(new FormatChangeRequest { FontSizePt = target });
        }

        private void ColorBtn_Paint(object sender, PaintEventArgs e)
        {
            Rectangle r = colorBtn.ClientRectangle;
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (Font f = new Font("Segoe UI", 9F, FontStyle.Bold))
            using (Brush ink = new SolidBrush(XPenTheme.Ink)) {
                e.Graphics.DrawString("A", f, ink, new RectangleF(r.X, r.Y - S(2), r.Width, r.Height - S(4)), sf);
            }

            Color swatch = Color.Transparent;
            if (currentColor != null) {
                switch (currentColor.Kind) {
                    case SpecialColor.ColorKind.Black: swatch = Color.Black; break;
                    case SpecialColor.ColorKind.LowerPurple: swatch = SwopColorConverter.CmykToRgbColor(lowerPurple); break;
                    case SpecialColor.ColorKind.Custom: swatch = SwopColorConverter.CmykToRgbColor(currentColor.CustomColor); break;
                    case SpecialColor.ColorKind.UpperPurple: swatch = SwopColorConverter.CmykToRgbColor(defaultPurple); break;
                }
            }
            Rectangle bar = new Rectangle(S(4), r.Bottom - S(6), r.Width - S(8), S(3));
            if (swatch == Color.Transparent) {
                using (Pen p = new Pen(XPenTheme.Muted, 1) { DashStyle = DashStyle.Dot })
                    e.Graphics.DrawRectangle(p, bar);
            }
            else {
                using (Brush b = new SolidBrush(swatch))
                    e.Graphics.FillRectangle(b, bar);
            }
        }

        private void ColorBtn_Click(object sender, EventArgs e)
        {
            var menu = new ContextMenuStrip();
            void AddSwatch(string title, SpecialColor sc, Color preview)
            {
                Bitmap bmp = new Bitmap(14, 14);
                using (Graphics g = Graphics.FromImage(bmp))
                using (Brush b = new SolidBrush(preview))
                using (Pen p = new Pen(Color.Gray)) {
                    g.FillRectangle(b, 1, 1, 11, 11);
                    g.DrawRectangle(p, 1, 1, 11, 11);
                }
                var item = new ToolStripMenuItem(title, bmp);
                item.Checked = object.Equals(currentColor, sc);
                item.Click += (s2, e2) => {
                    FormatChanged?.Invoke(new FormatChangeRequest { Color = sc });
                    RequestRefocus?.Invoke();
                };
                menu.Items.Add(item);
            }

            AddSwatch(L("顶层紫 (Upper Purple)", "上層紫 (Upper Purple)", "Upper Purple"), SpecialColor.UpperPurple, SwopColorConverter.CmykToRgbColor(defaultPurple));
            AddSwatch(L("底层紫 (Lower Purple)", "底層紫 (Lower Purple)", "Lower Purple"), SpecialColor.LowerPurple, SwopColorConverter.CmykToRgbColor(lowerPurple));
            AddSwatch(L("黑色 (Black)", "黑色 (Black)", "Black"), SpecialColor.Black, Color.Black);
            menu.Items.Add(new ToolStripSeparator());

            void AddIofCmykSwatch(string title, float c, float m, float y, float k)
            {
                CmykColor cmyk = CmykColor.FromCmyk(c, m, y, k);
                AddSwatch(title, new SpecialColor(cmyk), SwopColorConverter.CmykToRgbColor(cmyk));
            }

            // Strictly IOF ISOM 2017-2 / ISSprOM 2019-2 Printing & Colour Definitions CMYK palette
            AddIofCmykSwatch(L("棕色 (Brown)", "棕色 (Brown)", "Brown"), 0.25F, 0.75F, 1.00F, 0.00F);
            AddIofCmykSwatch(L("蓝色 (Blue)", "藍色 (Blue)", "Blue"), 1.00F, 0.00F, 0.00F, 0.00F);
            AddIofCmykSwatch(L("绿色 (Green)", "綠色 (Green)", "Green"), 0.76F, 0.00F, 0.91F, 0.00F);
            AddIofCmykSwatch(L("黄色 (Yellow)", "黃色 (Yellow)", "Yellow"), 0.00F, 0.27F, 0.79F, 0.00F);
            AddIofCmykSwatch(L("橄榄绿 (Olive Green)", "橄欖綠 (Olive Green)", "Olive Green"), 0.38F, 0.27F, 1.00F, 0.00F);
            AddIofCmykSwatch(L("灰色 (Grey)", "灰色 (Grey)", "Grey"), 0.00F, 0.00F, 0.00F, 0.50F);
            AddIofCmykSwatch(L("白色 (White)", "白色 (White)", "White"), 0.00F, 0.00F, 0.00F, 0.00F);
            menu.Items.Add(new ToolStripSeparator());

            var more = new ToolStripMenuItem(L("自定义 CMYK 颜色...", "自訂 CMYK 色彩...", "Custom CMYK Color..."));
            more.Click += (s2, e2) => {
                using (var dlg = new ColorChooserDialog()) {
                    dlg.Color = GetCurrentCmykColor();
                    if (dlg.ShowDialog(FindForm()) == DialogResult.OK) {
                        var sc = new SpecialColor(dlg.Color);
                        FormatChanged?.Invoke(new FormatChangeRequest { Color = sc });
                    }
                }
                RequestRefocus?.Invoke();
            };
            menu.Items.Add(more);
            menu.Closed += (s2, e2) => BeginInvoke((Action)(() => { if (isEditMode) RequestRefocus?.Invoke(); }));
            menu.Show(colorBtn, new Point(0, colorBtn.Height));
        }

        private CmykColor GetCurrentCmykColor()
        {
            if (currentColor == null)
                return defaultPurple;
            switch (currentColor.Kind) {
                case SpecialColor.ColorKind.Black:
                    return CmykColor.FromCmyk(0F, 0F, 0F, 1F);
                case SpecialColor.ColorKind.LowerPurple:
                    return lowerPurple;
                case SpecialColor.ColorKind.Custom:
                    return currentColor.CustomColor ?? CmykColor.FromCmyk(0F, 0F, 0F, 1F);
                case SpecialColor.ColorKind.UpperPurple:
                default:
                    return defaultPurple;
            }
        }

        private void OutlineDropBtn_Click(object sender, EventArgs e)
        {
            var menu = new ContextMenuStrip();
            void AddPreset(string label, float widthMm)
            {
                var item = new ToolStripMenuItem(label) {
                    Checked = Math.Abs(currentOutlineWidth - widthMm) < 0.01F
                };
                item.Click += (s2, e2) => {
                    if (widthMm > 0) lastNonZeroOutlineWidth = widthMm;
                    FormatChanged?.Invoke(new FormatChangeRequest { OutlineWidth = widthMm });
                    RequestRefocus?.Invoke();
                };
                menu.Items.Add(item);
            }
            AddPreset(L("无白边 (0 mm)", "無白邊 (0 mm)", "None (0 mm)"), 0F);
            AddPreset(L("细 (0.20 mm)", "細 (0.20 mm)", "Thin (0.20 mm)"), 0.20F);
            AddPreset(L("中 (0.35 mm)", "中 (0.35 mm)", "Medium (0.35 mm)"), 0.35F);
            AddPreset(L("粗 (0.50 mm)", "粗 (0.50 mm)", "Thick (0.50 mm)"), 0.50F);
            AddPreset(L("特粗 (0.80 mm)", "特粗 (0.80 mm)", "Extra Thick (0.80 mm)"), 0.80F);
            menu.Items.Add(new ToolStripSeparator());

            var custom = new ToolStripMenuItem(L("自定义宽度...", "自訂寬度...", "Custom Width..."));
            custom.Click += (s2, e2) => {
                float? entered = PromptOutlineWidth(currentOutlineWidth > 0 ? currentOutlineWidth : lastNonZeroOutlineWidth);
                if (entered.HasValue) {
                    if (entered.Value > 0) lastNonZeroOutlineWidth = entered.Value;
                    FormatChanged?.Invoke(new FormatChangeRequest { OutlineWidth = entered.Value });
                }
                RequestRefocus?.Invoke();
            };
            menu.Items.Add(custom);
            menu.Show(outlineCheck, new Point(0, outlineCheck.Height));
        }

        private float? PromptOutlineWidth(float initial)
        {
            using (var dlg = new Form {
                Text = L("白边宽度 (mm)", "白邊寬度 (mm)", "Outline Width (mm)"),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false,
                MaximizeBox = false,
                ClientSize = new Size(S(240), S(95))
            }) {
                var num = new NumericUpDown {
                    DecimalPlaces = 2,
                    Increment = 0.05M,
                    Minimum = 0M,
                    Maximum = 5M,
                    Value = (decimal)Math.Max(0F, Math.Min(5F, initial)),
                    Bounds = new Rectangle(S(16), S(16), S(208), S(24))
                };
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Bounds = new Rectangle(S(64), S(54), S(75), S(26)) };
                var cancel = new Button { Text = L("取消", "取消", "Cancel"), DialogResult = DialogResult.Cancel, Bounds = new Rectangle(S(149), S(54), S(75), S(26)) };
                dlg.Controls.AddRange(new Control[] { num, ok, cancel });
                dlg.AcceptButton = ok;
                dlg.CancelButton = cancel;
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                    return (float)num.Value;
                return null;
            }
        }

        private void MacroBtn_Click(object sender, EventArgs e)
        {
            var menu = new ContextMenuStrip();
            void AddMacro(string label, string token)
            {
                var item = new ToolStripMenuItem(label + "  " + token);
                item.Click += (s2, e2) => {
                    MacroInserted?.Invoke(token);
                    RequestRefocus?.Invoke();
                };
                menu.Items.Add(item);
            }

            AddMacro(L("赛事名称", "賽事名稱", "Event Title"), TextMacros.EventTitle);
            AddMacro(L("线路名称", "路線名稱", "Course Name"), TextMacros.CourseName);
            AddMacro(L("线路分段", "路線分段", "Course Part"), TextMacros.CoursePart);
            AddMacro(L("分叉/变化", "分叉/變化", "Variation"), TextMacros.Variation);
            AddMacro(L("接力队号", "接力隊號", "Relay Team"), TextMacros.RelayTeam);
            AddMacro(L("接力棒次", "接力棒次", "Relay Leg"), TextMacros.RelayLeg);
            AddMacro(L("线路长度", "路線長度", "Course Length"), TextMacros.CourseLength);
            AddMacro(L("线路爬高", "路線爬高", "Course Climb"), TextMacros.CourseClimb);
            AddMacro(L("打印比例尺", "列印比例尺", "Print Scale"), TextMacros.PrintScale);
            AddMacro(L("组别列表", "組別列表", "Class List"), TextMacros.ClassList);
            AddMacro(L("赛事文件名", "賽事檔名", "File Name"), TextMacros.FileName);
            AddMacro(L("地图文件名", "地圖檔名", "Map File Name"), TextMacros.MapFileName);
            menu.Show(macroBtn, new Point(0, macroBtn.Height));
        }

        private void DrawAlignIcon(Graphics g, Rectangle r, TextSymDefHorizAlignment align)
        {
            int x1 = r.Left + S(5);
            int x2 = r.Right - S(5);
            int full = Math.Max(4, x2 - x1);
            int shortW = (int)(full * 0.62F);
            int midW = (int)(full * 0.80F);
            int y = r.Top + S(6);
            int step = S(4);

            using (Pen p = new Pen(XPenTheme.Ink, 1.5F)) {
                int[] widths = { full, shortW, midW, shortW };
                for (int i = 0; i < widths.Length; ++i) {
                    int w = widths[i];
                    int lx = align == TextSymDefHorizAlignment.Left ? x1 :
                             align == TextSymDefHorizAlignment.Right ? x2 - w :
                             x1 + (full - w) / 2;
                    g.DrawLine(p, lx, y + i * step, lx + w, y + i * step);
                }
            }
        }

        private void DrawFontSizeIcon(Graphics g, Rectangle r, bool increase)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            float fontPt = increase ? 10.5F : 8.0F;
            RectangleF textRect = new RectangleF(r.X + S(1), r.Y + (increase ? S(1) : S(3)), r.Width - S(7), r.Height - S(2));
            using (Font f = new Font("Segoe UI", fontPt, FontStyle.Regular))
            using (Brush ink = new SolidBrush(XPenTheme.Ink))
            using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) {
                g.DrawString("A", f, ink, textRect, sf);
            }

            // Small PowerPoint-style ▲ / ▼ triangle at upper right
            float cx = r.Right - S(6);
            float cy = r.Top + S(7);
            float hw = 3.0F * DpiScale;
            float hh = 2.6F * DpiScale;
            PointF[] tri = increase
                ? new[] { new PointF(cx, cy - hh * 0.6F), new PointF(cx - hw, cy + hh * 0.6F), new PointF(cx + hw, cy + hh * 0.6F) }
                : new[] { new PointF(cx - hw, cy - hh * 0.6F), new PointF(cx + hw, cy - hh * 0.6F), new PointF(cx, cy + hh * 0.6F) };
            using (Brush arrowBrush = new SolidBrush(increase ? XPenTheme.Pen : XPenTheme.Ink)) {
                g.FillPolygon(arrowBrush, tri);
            }
        }

        private void DrawItalicIcon(Graphics g, Rectangle r)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cx = r.X + r.Width * 0.5F;
            float cy = r.Y + r.Height * 0.5F;
            float halfH = 5.0F * DpiScale;
            float slant = 1.8F * DpiScale;
            float serif = 3.0F * DpiScale;
            float topY = cy - halfH;
            float botY = cy + halfH;
            float topX = cx + slant;
            float botX = cx - slant;

            using (Pen p = new Pen(XPenTheme.Ink, Math.Max(1.4F, 1.5F * DpiScale))) {
                p.StartCap = LineCap.Flat;
                p.EndCap = LineCap.Flat;
                // Top serif bar, slanted diagonal stem, bottom serif bar -> classic italic uppercase 'I'
                g.DrawLine(p, topX - serif, topY, topX + serif, topY);
                g.DrawLine(p, topX, topY, botX, botY);
                g.DrawLine(p, botX - serif, botY, botX + serif, botY);
            }
        }
    }
}
