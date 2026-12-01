using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PurplePen
{
    /// <summary>
    /// Native-styled dialog for unifying control description width, columns, and page-relative position across courses.
    /// Scales cleanly under PerMonitorV2 DPI.
    /// </summary>
    public partial class UnifyDescriptionsDialog : BaseDialog
    {
        class SourceEntry
        {
            public DescriptionTargetInfo Info;
            public override string ToString()
            {
                return string.Format("{0}（宽 {1:0.0} mm，{2} 列）", Info.DisplayName, Info.CurrentWidthPaperMm, Info.CurrentColumns);
            }
        }

        class TargetEntry
        {
            public DescriptionTargetInfo Info;
            public override string ToString()
            {
                string tag = "";
                if (Info.IsCurrentCourse && Info.IsSharedSpecial)
                    tag = " [当前/共享]";
                else if (Info.IsCurrentCourse)
                    tag = " [当前]";
                else if (Info.IsSharedSpecial)
                    tag = " [共享]";

                return string.Format("{0}{1}  —  宽 {2:0.0} mm，{3} 列，1:{4:0}",
                    Info.DisplayName, tag, Info.CurrentWidthPaperMm, Info.CurrentColumns, Info.PrintScale);
            }
        }

        GroupBox groupSource, groupParams, groupTargets;
        ComboBox comboSource;
        Button extractButton, loadCopiedButton;
        CheckBox checkWidth, checkColumns, checkPosition;
        NumericUpDown numWidth, numColumns, numOffsetX, numOffsetY;
        ComboBox comboAnchor;
        Label labelAnchor, labelOffsetX, labelOffsetY, labelWidthUnit, labelColsUnit, labelOffsetXUnit, labelOffsetYUnit;
        CheckedListBox checkTargets;
        Button selectAllButton, selectOthersButton, selectNoneButton;
        Label resultLabel, hintLabel;
        Button okButton, cancelButton;

        List<DescriptionTargetInfo> allTargets = new List<DescriptionTargetInfo>();
        bool[] checkedState = new bool[0];
        DescriptionLayoutStyle copiedStyle;
        bool hasCopiedStyle = false;
        bool updatingControls = false;
        bool offsetsFollowSource = true;

        public UnifyDescriptionsDialog()
        {
            Font = SystemFonts.MessageBoxFont;
            BuildNativeUi();
        }

        float DpiScale
        {
            get { return (DeviceDpi > 0) ? (DeviceDpi / 96.0F) : 1.0F; }
        }

        int S(int logicalPx)
        {
            return (int)Math.Round(logicalPx * DpiScale);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            PerformDialogLayout();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            PerformDialogLayout();
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            PerformDialogLayout();
        }

        public void SetTargets(DescriptionTargetInfo[] targets, DescriptionLayoutStyle initialCopiedStyle)
        {
            allTargets.Clear();
            comboSource.Items.Clear();
            checkTargets.Items.Clear();

            copiedStyle = (initialCopiedStyle != null) ? initialCopiedStyle.Clone() : null;
            hasCopiedStyle = (copiedStyle != null);

            if (targets != null) {
                for (int i = 0; i < targets.Length; ++i)
                    allTargets.Add(targets[i]);
            }

            int defaultSourceIndex = 0;
            checkedState = new bool[allTargets.Count];

            for (int i = 0; i < allTargets.Count; ++i) {
                DescriptionTargetInfo info = allTargets[i];
                if (info.IsCurrentCourse)
                    defaultSourceIndex = i;

                SourceEntry sourceEntry = new SourceEntry();
                sourceEntry.Info = info;
                comboSource.Items.Add(sourceEntry);

                TargetEntry targetEntry = new TargetEntry();
                targetEntry.Info = info;
                checkTargets.Items.Add(targetEntry, true);
                checkedState[i] = true;
            }

            loadCopiedButton.Visible = hasCopiedStyle;
            loadCopiedButton.Enabled = hasCopiedStyle;

            if (comboSource.Items.Count > 0) {
                updatingControls = true;
                comboSource.SelectedIndex = defaultSourceIndex;
                updatingControls = false;
                LoadStyleFromSource(allTargets[defaultSourceIndex], false);
            }
            else if (copiedStyle != null) {
                ApplyStyleToControls(copiedStyle);
            }

            UpdateState();
            PerformDialogLayout();
        }

        public DescriptionLayoutStyle SelectedStyle
        {
            get
            {
                DescriptionLayoutStyle style = new DescriptionLayoutStyle();
                style.ApplyWidth = checkWidth.Checked;
                style.WidthPaperMm = (float)numWidth.Value;
                style.ApplyColumns = checkColumns.Checked;
                style.NumColumns = (int)numColumns.Value;
                style.ApplyPosition = checkPosition.Checked;
                style.Anchor = SelectedAnchor;
                style.HorizontalOffsetPaperMm = (float)numOffsetX.Value;
                style.VerticalOffsetPaperMm = (float)numOffsetY.Value;

                SourceEntry source = comboSource.SelectedItem as SourceEntry;
                style.SourceLabel = (source != null) ? source.Info.DisplayName : "";
                return style;
            }
        }

        public List<CourseDesignator> SelectedTargets
        {
            get
            {
                List<CourseDesignator> selected = new List<CourseDesignator>();
                for (int i = 0; i < allTargets.Count && i < checkedState.Length; ++i) {
                    if (checkedState[i])
                        selected.Add(allTargets[i].CourseDesignator);
                }
                return selected;
            }
        }

        DescriptionPageAnchor SelectedAnchor
        {
            get
            {
                int idx = comboAnchor.SelectedIndex;
                if (idx >= 0 && idx <= 3)
                    return (DescriptionPageAnchor)idx;
                return DescriptionPageAnchor.TopLeft;
            }
        }

        void BuildNativeUi()
        {
            AutoScaleMode = AutoScaleMode.None;
            Text = "统一检查点说明排版";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            HelpButton = false;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = SystemColors.Control;
            ForeColor = SystemColors.ControlText;

            // === Group 1: Source ===
            groupSource = new GroupBox();
            groupSource.Text = "样式来源（可选模板）";

            comboSource = new ComboBox();
            comboSource.DropDownStyle = ComboBoxStyle.DropDownList;
            comboSource.SelectedIndexChanged += delegate {
                if (!updatingControls) {
                    SourceEntry entry = comboSource.SelectedItem as SourceEntry;
                    if (entry != null)
                        LoadStyleFromSource(entry.Info, false);
                    UpdateState();
                }
            };

            extractButton = CreateNativeButton("提取样式");
            extractButton.Click += delegate {
                SourceEntry entry = comboSource.SelectedItem as SourceEntry;
                if (entry != null)
                    LoadStyleFromSource(entry.Info, true);
                UpdateState();
            };

            loadCopiedButton = CreateNativeButton("已复制样式");
            loadCopiedButton.Visible = false;
            loadCopiedButton.Click += delegate {
                if (copiedStyle != null) {
                    ApplyStyleToControls(copiedStyle);
                    UpdateState();
                }
            };

            groupSource.Controls.Add(comboSource);
            groupSource.Controls.Add(extractButton);
            groupSource.Controls.Add(loadCopiedButton);

            // === Group 2: Layout Parameters ===
            groupParams = new GroupBox();
            groupParams.Text = "排版参数（按纸面实际 mm 自动换算各路线比例尺）";

            checkWidth = CreateNativeCheckBox("统一宽度：", true);
            checkWidth.CheckedChanged += delegate { UpdateState(); };

            numWidth = CreateNativeNumeric(10.0M, 300.0M, 1, 1.0M, 40.0M);
            labelWidthUnit = CreateNativeLabel("mm");

            checkColumns = CreateNativeCheckBox("统一列数：", true);
            checkColumns.CheckedChanged += delegate { UpdateState(); };

            numColumns = CreateNativeNumeric(1M, 10M, 0, 1M, 1M);
            labelColsUnit = CreateNativeLabel("列");

            checkPosition = CreateNativeCheckBox("统一页面相对位置", true);
            checkPosition.CheckedChanged += delegate { UpdateState(); };

            labelAnchor = CreateNativeLabel("对齐基准角：");

            comboAnchor = new ComboBox();
            comboAnchor.DropDownStyle = ComboBoxStyle.DropDownList;
            comboAnchor.Items.AddRange(new object[] { "左上角", "右上角", "左下角", "右下角" });
            comboAnchor.SelectedIndex = 0;
            comboAnchor.SelectedIndexChanged += delegate {
                UpdateAnchorLabels();
                if (!updatingControls && offsetsFollowSource) {
                    SourceEntry entry = comboSource.SelectedItem as SourceEntry;
                    if (entry != null)
                        LoadOffsetsForAnchor(entry.Info, SelectedAnchor);
                }
            };

            labelOffsetX = CreateNativeLabel("距左边：");
            numOffsetX = CreateNativeNumeric(-200.0M, 500.0M, 1, 1.0M, 5.0M);
            numOffsetX.ValueChanged += delegate {
                if (!updatingControls)
                    offsetsFollowSource = false;
            };
            labelOffsetXUnit = CreateNativeLabel("mm");

            labelOffsetY = CreateNativeLabel("距上边：");
            numOffsetY = CreateNativeNumeric(-200.0M, 500.0M, 1, 1.0M, 5.0M);
            numOffsetY.ValueChanged += delegate {
                if (!updatingControls)
                    offsetsFollowSource = false;
            };
            labelOffsetYUnit = CreateNativeLabel("mm");

            groupParams.Controls.Add(checkWidth);
            groupParams.Controls.Add(numWidth);
            groupParams.Controls.Add(labelWidthUnit);
            groupParams.Controls.Add(checkColumns);
            groupParams.Controls.Add(numColumns);
            groupParams.Controls.Add(labelColsUnit);
            groupParams.Controls.Add(checkPosition);
            groupParams.Controls.Add(labelAnchor);
            groupParams.Controls.Add(comboAnchor);
            groupParams.Controls.Add(labelOffsetX);
            groupParams.Controls.Add(numOffsetX);
            groupParams.Controls.Add(labelOffsetXUnit);
            groupParams.Controls.Add(labelOffsetY);
            groupParams.Controls.Add(numOffsetY);
            groupParams.Controls.Add(labelOffsetYUnit);

            // === Group 3: Target Courses ===
            groupTargets = new GroupBox();
            groupTargets.Text = "应用到路线（仅包含已添加检查点说明表的路线）";

            checkTargets = new CheckedListBox();
            checkTargets.CheckOnClick = true;
            checkTargets.IntegralHeight = false;
            checkTargets.ItemCheck += delegate(object sender, ItemCheckEventArgs e) {
                if (e.Index >= 0 && e.Index < checkedState.Length)
                    checkedState[e.Index] = (e.NewValue == CheckState.Checked);
                UpdateState();
            };

            selectAllButton = CreateNativeButton("全选");
            selectAllButton.Click += delegate { SelectAll(); };

            selectOthersButton = CreateNativeButton("仅选其他路线");
            selectOthersButton.Click += delegate { SelectOthersOnly(); };

            selectNoneButton = CreateNativeButton("全不选");
            selectNoneButton.Click += delegate { SelectNone(); };

            groupTargets.Controls.Add(checkTargets);
            groupTargets.Controls.Add(selectAllButton);
            groupTargets.Controls.Add(selectOthersButton);
            groupTargets.Controls.Add(selectNoneButton);

            // === Footer ===
            resultLabel = new Label();
            resultLabel.AutoSize = true;

            hintLabel = new Label();
            hintLabel.AutoSize = true;
            hintLabel.ForeColor = Color.FromArgb(0x44, 0x44, 0x44);
            hintLabel.Text = "提示：不会为没有说明表的路线自动创建新表；若原说明表由多条路线共享，修改后将自动拆分为独立对象。";

            okButton = CreateNativeButton("确定");
            okButton.DialogResult = DialogResult.OK;

            cancelButton = CreateNativeButton("取消");
            cancelButton.DialogResult = DialogResult.Cancel;

            AcceptButton = okButton;
            CancelButton = cancelButton;

            Controls.Add(groupSource);
            Controls.Add(groupParams);
            Controls.Add(groupTargets);
            Controls.Add(resultLabel);
            Controls.Add(hintLabel);
            Controls.Add(okButton);
            Controls.Add(cancelButton);

            PerformDialogLayout();
        }

        void SizeButton(Button btn, int minLogicalWidth, int minLogicalHeight)
        {
            btn.AutoSize = false;
            btn.TextAlign = ContentAlignment.MiddleCenter;
            btn.UseCompatibleTextRendering = false;

            Size textSize = TextRenderer.MeasureText(btn.Text, btn.Font);
            int width = Math.Max(S(minLogicalWidth), textSize.Width + S(20));
            int height = Math.Max(S(minLogicalHeight), textSize.Height + S(10));
            btn.Size = new Size(width, height);
        }

        static int MeasuredHeight(Control ctrl)
        {
            return Math.Max(ctrl.Height, ctrl.GetPreferredSize(Size.Empty).Height);
        }

        void PerformDialogLayout()
        {
            SuspendLayout();
            groupSource.SuspendLayout();
            groupParams.SuspendLayout();
            groupTargets.SuspendLayout();

            SizeButton(extractButton, 76, 26);
            SizeButton(loadCopiedButton, 88, 26);
            SizeButton(selectAllButton, 74, 26);
            SizeButton(selectOthersButton, 108, 26);
            SizeButton(selectNoneButton, 74, 26);
            SizeButton(okButton, 90, 26);
            SizeButton(cancelButton, 90, 26);

            int outerMargin = S(12);
            int innerPadX = S(12);
            int innerPadBottom = S(12);
            int groupTopPad = Math.Max(S(20), TextRenderer.MeasureText("测", Font).Height + S(8));
            int groupGap = S(10);
            int gap = S(8);
            int rowGap = S(8);
            int indent = S(20);

            numWidth.Width = S(80);
            numColumns.Width = S(64);
            numOffsetX.Width = S(80);
            numOffsetY.Width = S(80);

            int maxAnchorW = 0;
            for (int i = 0; i < comboAnchor.Items.Count; ++i) {
                Size sz = TextRenderer.MeasureText(comboAnchor.Items[i].ToString(), comboAnchor.Font);
                if (sz.Width > maxAnchorW)
                    maxAnchorW = sz.Width;
            }
            comboAnchor.Width = Math.Max(S(100), maxAnchorW + S(32));

            // Measure column widths inside groupParams so labels never collide with inputs at any DPI.
            int checkWidthW = checkWidth.GetPreferredSize(Size.Empty).Width;
            int labelAnchorW = indent + labelAnchor.GetPreferredSize(Size.Empty).Width;
            int labelOffsetXW = indent + Math.Max(
                TextRenderer.MeasureText("距左边：", labelOffsetX.Font).Width,
                TextRenderer.MeasureText("距右边：", labelOffsetX.Font).Width) + S(4);
            int col1LabelW = Math.Max(checkWidthW, Math.Max(labelAnchorW, labelOffsetXW));
            int col1InputX = innerPadX + col1LabelW + gap;

            int unitWidthW = labelWidthUnit.GetPreferredSize(Size.Empty).Width;
            int unitOffsetXW = labelOffsetXUnit.GetPreferredSize(Size.Empty).Width;
            int col1End = Math.Max(col1InputX + numWidth.Width + S(6) + unitWidthW,
                Math.Max(col1InputX + comboAnchor.Width, col1InputX + numOffsetX.Width + S(6) + unitOffsetXW));

            int checkColsW = checkColumns.GetPreferredSize(Size.Empty).Width;
            int labelOffsetYW = Math.Max(
                TextRenderer.MeasureText("距上边：", labelOffsetY.Font).Width,
                TextRenderer.MeasureText("距下边：", labelOffsetY.Font).Width) + S(4);
            int col2LabelW = Math.Max(checkColsW, labelOffsetYW);

            int unitColsW = labelColsUnit.GetPreferredSize(Size.Empty).Width;
            int unitOffsetYW = labelOffsetYUnit.GetPreferredSize(Size.Empty).Width;
            int col2RightSpan = col2LabelW + gap + Math.Max(numColumns.Width + S(6) + unitColsW, numOffsetY.Width + S(6) + unitOffsetYW);

            int col2LabelX = col1End + S(24);
            int group2NeededInnerW = (col2LabelX - innerPadX) + col2RightSpan;
            int group1ButtonsW = extractButton.Width + (hasCopiedStyle ? (gap + loadCopiedButton.Width) : 0);
            int group1NeededInnerW = S(220) + gap + group1ButtonsW;
            int group3ButtonsW = selectAllButton.Width + gap + selectOthersButton.Width + gap + selectNoneButton.Width;
            int captionNeededW = Math.Max(
                TextRenderer.MeasureText(groupSource.Text, Font).Width,
                Math.Max(TextRenderer.MeasureText(groupParams.Text, Font).Width,
                         TextRenderer.MeasureText(groupTargets.Text, Font).Width)) + S(16);

            int innerWidth = Math.Max(S(480), Math.Max(captionNeededW,
                Math.Max(group2NeededInnerW, Math.Max(group1NeededInnerW, group3ButtonsW))));
            int groupWidth = innerWidth + 2 * innerPadX;
            int clientWidth = groupWidth + 2 * outerMargin;
            int innerRight = groupWidth - innerPadX;

            // === Group 1: Source ===
            int gy = groupTopPad;
            int btnRight = innerRight;
            if (hasCopiedStyle) {
                loadCopiedButton.Left = btnRight - loadCopiedButton.Width;
                btnRight = loadCopiedButton.Left - gap;
            }
            extractButton.Left = btnRight - extractButton.Width;
            int comboWidth = Math.Max(S(140), extractButton.Left - gap - innerPadX);
            int comboSourceH = MeasuredHeight(comboSource);
            comboSource.Size = new Size(comboWidth, comboSourceH);

            int row1H = Math.Max(comboSourceH, extractButton.Height);
            comboSource.Location = new Point(innerPadX, gy + (row1H - comboSourceH) / 2);
            extractButton.Top = gy + (row1H - extractButton.Height) / 2;
            if (hasCopiedStyle)
                loadCopiedButton.Top = gy + (row1H - loadCopiedButton.Height) / 2;

            groupSource.Location = new Point(outerMargin, outerMargin);
            groupSource.Size = new Size(groupWidth, gy + row1H + innerPadBottom);

            // === Group 2: Layout Parameters ===
            gy = groupTopPad;
            int col2InputX = col2LabelX + col2LabelW + gap;

            int checkWidthH = checkWidth.GetPreferredSize(Size.Empty).Height;
            int numWidthH = MeasuredHeight(numWidth);
            int checkColsH = checkColumns.GetPreferredSize(Size.Empty).Height;
            int numColsH = MeasuredHeight(numColumns);
            int labelWidthUnitH = labelWidthUnit.GetPreferredSize(Size.Empty).Height;
            int labelColsUnitH = labelColsUnit.GetPreferredSize(Size.Empty).Height;
            int r2H = Math.Max(Math.Max(checkWidthH, numWidthH), Math.Max(checkColsH, numColsH));
            checkWidth.Location = new Point(innerPadX, gy + (r2H - checkWidthH) / 2);
            numWidth.Location = new Point(col1InputX, gy + (r2H - numWidthH) / 2);
            labelWidthUnit.Location = new Point(numWidth.Right + S(6), gy + (r2H - labelWidthUnitH) / 2);
            checkColumns.Location = new Point(col2LabelX, gy + (r2H - checkColsH) / 2);
            numColumns.Location = new Point(col2InputX, gy + (r2H - numColsH) / 2);
            labelColsUnit.Location = new Point(numColumns.Right + S(6), gy + (r2H - labelColsUnitH) / 2);
            gy += r2H + rowGap;

            int checkPosH = checkPosition.GetPreferredSize(Size.Empty).Height;
            checkPosition.Location = new Point(innerPadX, gy);
            gy += checkPosH + rowGap;

            int labelAnchorH = labelAnchor.GetPreferredSize(Size.Empty).Height;
            int comboAnchorH = MeasuredHeight(comboAnchor);
            int r3H = Math.Max(labelAnchorH, comboAnchorH);
            labelAnchor.Location = new Point(innerPadX + indent, gy + (r3H - labelAnchorH) / 2);
            comboAnchor.Location = new Point(col1InputX, gy + (r3H - comboAnchorH) / 2);
            gy += r3H + rowGap;

            int labelOffsetXH = labelOffsetX.GetPreferredSize(Size.Empty).Height;
            int numOffsetXH = MeasuredHeight(numOffsetX);
            int labelOffsetXUnitH = labelOffsetXUnit.GetPreferredSize(Size.Empty).Height;
            int labelOffsetYH = labelOffsetY.GetPreferredSize(Size.Empty).Height;
            int numOffsetYH = MeasuredHeight(numOffsetY);
            int labelOffsetYUnitH = labelOffsetYUnit.GetPreferredSize(Size.Empty).Height;
            int r4H = Math.Max(Math.Max(labelOffsetXH, numOffsetXH), Math.Max(labelOffsetYH, numOffsetYH));
            labelOffsetX.Location = new Point(innerPadX + indent, gy + (r4H - labelOffsetXH) / 2);
            numOffsetX.Location = new Point(col1InputX, gy + (r4H - numOffsetXH) / 2);
            labelOffsetXUnit.Location = new Point(numOffsetX.Right + S(6), gy + (r4H - labelOffsetXUnitH) / 2);
            labelOffsetY.Location = new Point(col2LabelX, gy + (r4H - labelOffsetYH) / 2);
            numOffsetY.Location = new Point(col2InputX, gy + (r4H - numOffsetYH) / 2);
            labelOffsetYUnit.Location = new Point(numOffsetY.Right + S(6), gy + (r4H - labelOffsetYUnitH) / 2);
            gy += r4H + innerPadBottom;

            groupParams.Location = new Point(outerMargin, groupSource.Bottom + groupGap);
            groupParams.Size = new Size(groupWidth, gy);

            // === Group 3: Target Courses ===
            gy = groupTopPad;
            checkTargets.Location = new Point(innerPadX, gy);
            checkTargets.Size = new Size(innerRight - innerPadX, S(132));
            gy = checkTargets.Bottom + S(8);

            selectAllButton.Location = new Point(innerPadX, gy);
            selectOthersButton.Location = new Point(selectAllButton.Right + gap, gy);
            selectNoneButton.Location = new Point(selectOthersButton.Right + gap, gy);
            gy += selectAllButton.Height + innerPadBottom;

            groupTargets.Location = new Point(outerMargin, groupParams.Bottom + groupGap);
            groupTargets.Size = new Size(groupWidth, gy);

            // === Footer ===
            int footerTop = groupTargets.Bottom + S(10);
            int maxFooterWidth = clientWidth - 2 * outerMargin;
            resultLabel.MaximumSize = new Size(maxFooterWidth, 0);
            resultLabel.Location = new Point(outerMargin, footerTop);
            int resultH = resultLabel.GetPreferredSize(new Size(maxFooterWidth, 0)).Height;

            hintLabel.MaximumSize = new Size(maxFooterWidth, 0);
            hintLabel.Location = new Point(outerMargin, footerTop + resultH + S(6));
            int hintH = hintLabel.GetPreferredSize(new Size(maxFooterWidth, 0)).Height;

            int buttonsTop = hintLabel.Top + hintH + S(12);
            cancelButton.Location = new Point(clientWidth - outerMargin - cancelButton.Width, buttonsTop);
            okButton.Location = new Point(cancelButton.Left - S(6) - okButton.Width, buttonsTop);

            ClientSize = new Size(clientWidth, okButton.Bottom + outerMargin);

            groupTargets.ResumeLayout(true);
            groupParams.ResumeLayout(true);
            groupSource.ResumeLayout(true);
            ResumeLayout(true);
        }

        CheckBox CreateNativeCheckBox(string text, bool isChecked)
        {
            CheckBox check = new CheckBox();
            check.Text = text;
            check.Checked = isChecked;
            check.AutoSize = true;
            check.UseVisualStyleBackColor = true;
            return check;
        }

        NumericUpDown CreateNativeNumeric(decimal min, decimal max, int decimals, decimal increment, decimal initial)
        {
            NumericUpDown num = new NumericUpDown();
            num.Minimum = min;
            num.Maximum = max;
            num.DecimalPlaces = decimals;
            num.Increment = increment;
            num.Value = ClampNumeric(num, initial);
            return num;
        }

        Label CreateNativeLabel(string text)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.AutoSize = true;
            return lbl;
        }

        Button CreateNativeButton(string text)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.UseVisualStyleBackColor = true;
            return btn;
        }

        void LoadStyleFromSource(DescriptionTargetInfo source, bool forceEnableAll)
        {
            DescriptionLayoutStyle extracted = DescriptionLayoutUnifier.ExtractStyle(source);
            if (!forceEnableAll) {
                extracted.ApplyWidth = checkWidth.Checked;
                extracted.ApplyColumns = checkColumns.Checked;
                extracted.ApplyPosition = checkPosition.Checked;
            }
            ApplyStyleToControls(extracted);
            offsetsFollowSource = true;
        }

        void LoadOffsetsForAnchor(DescriptionTargetInfo source, DescriptionPageAnchor anchor)
        {
            float hOffset;
            float vOffset;
            DescriptionLayoutUnifier.ExtractOffsetsPaperMm(source.CurrentBoxRectMap, source.PageRectMap, source.ScaleRatio, anchor, out hOffset, out vOffset);

            updatingControls = true;
            numOffsetX.Value = ClampNumeric(numOffsetX, (decimal)Math.Round(hOffset, 1));
            numOffsetY.Value = ClampNumeric(numOffsetY, (decimal)Math.Round(vOffset, 1));
            updatingControls = false;
        }

        void ApplyStyleToControls(DescriptionLayoutStyle style)
        {
            updatingControls = true;
            checkWidth.Checked = style.ApplyWidth;
            numWidth.Value = ClampNumeric(numWidth, (decimal)Math.Round(style.WidthPaperMm, 1));
            checkColumns.Checked = style.ApplyColumns;
            numColumns.Value = ClampNumeric(numColumns, style.NumColumns);
            checkPosition.Checked = style.ApplyPosition;
            comboAnchor.SelectedIndex = (int)style.Anchor;
            numOffsetX.Value = ClampNumeric(numOffsetX, (decimal)Math.Round(style.HorizontalOffsetPaperMm, 1));
            numOffsetY.Value = ClampNumeric(numOffsetY, (decimal)Math.Round(style.VerticalOffsetPaperMm, 1));
            UpdateAnchorLabels();
            updatingControls = false;
            offsetsFollowSource = false;
        }

        static decimal ClampNumeric(NumericUpDown num, decimal value)
        {
            if (value < num.Minimum)
                return num.Minimum;
            if (value > num.Maximum)
                return num.Maximum;
            return value;
        }

        void UpdateAnchorLabels()
        {
            DescriptionPageAnchor anchor = SelectedAnchor;
            bool isLeft = (anchor == DescriptionPageAnchor.TopLeft || anchor == DescriptionPageAnchor.BottomLeft);
            bool isTop = (anchor == DescriptionPageAnchor.TopLeft || anchor == DescriptionPageAnchor.TopRight);

            labelOffsetX.Text = isLeft ? "距左边：" : "距右边：";
            labelOffsetY.Text = isTop ? "距上边：" : "距下边：";
        }

        void LayoutFooter()
        {
            int outerMargin = S(12);
            int maxFooterWidth = ClientSize.Width - 2 * outerMargin;
            if (maxFooterWidth <= 0)
                return;

            resultLabel.MaximumSize = new Size(maxFooterWidth, 0);
            int resultH = resultLabel.GetPreferredSize(new Size(maxFooterWidth, 0)).Height;
            hintLabel.MaximumSize = new Size(maxFooterWidth, 0);
            hintLabel.Location = new Point(outerMargin, resultLabel.Top + resultH + S(6));
            int hintH = hintLabel.GetPreferredSize(new Size(maxFooterWidth, 0)).Height;

            int buttonsTop = hintLabel.Top + hintH + S(12);
            cancelButton.Location = new Point(ClientSize.Width - outerMargin - cancelButton.Width, buttonsTop);
            okButton.Location = new Point(cancelButton.Left - S(6) - okButton.Width, buttonsTop);
            ClientSize = new Size(ClientSize.Width, okButton.Bottom + outerMargin);
        }

        void SelectAll()
        {
            for (int i = 0; i < checkTargets.Items.Count; ++i) {
                checkTargets.SetItemChecked(i, true);
                checkedState[i] = true;
            }
            UpdateState();
        }

        void SelectOthersOnly()
        {
            SourceEntry source = comboSource.SelectedItem as SourceEntry;
            for (int i = 0; i < checkTargets.Items.Count && i < allTargets.Count; ++i) {
                bool check = (source == null) || !allTargets[i].CourseDesignator.Equals(source.Info.CourseDesignator);
                checkTargets.SetItemChecked(i, check);
                checkedState[i] = check;
            }
            UpdateState();
        }

        void SelectNone()
        {
            for (int i = 0; i < checkTargets.Items.Count; ++i) {
                checkTargets.SetItemChecked(i, false);
                checkedState[i] = false;
            }
            UpdateState();
        }

        void UpdateState()
        {
            bool hasTargets = allTargets.Count > 0;
            bool widthOn = checkWidth.Checked;
            bool colsOn = checkColumns.Checked;
            bool posOn = checkPosition.Checked;

            comboSource.Enabled = hasTargets;
            extractButton.Enabled = hasTargets && comboSource.SelectedItem != null;
            numWidth.Enabled = labelWidthUnit.Enabled = widthOn;
            numColumns.Enabled = labelColsUnit.Enabled = colsOn;
            labelAnchor.Enabled = comboAnchor.Enabled = labelOffsetX.Enabled = numOffsetX.Enabled = labelOffsetXUnit.Enabled = labelOffsetY.Enabled = numOffsetY.Enabled = labelOffsetYUnit.Enabled = posOn;
            checkTargets.Enabled = hasTargets;
            selectAllButton.Enabled = selectNoneButton.Enabled = hasTargets;
            selectOthersButton.Enabled = hasTargets && allTargets.Count > 1;

            int selectedCount = SelectedTargets.Count;
            bool anyRule = widthOn || colsOn || posOn;

            if (!hasTargets) {
                resultLabel.Text = "当前赛事中没有已添加的检查点说明表。";
                resultLabel.ForeColor = Color.FromArgb(180, 40, 0);
                okButton.Enabled = false;
            }
            else if (!anyRule) {
                resultLabel.Text = "请至少勾选一项需要统一的排版属性。";
                resultLabel.ForeColor = Color.FromArgb(180, 40, 0);
                okButton.Enabled = false;
            }
            else if (selectedCount == 0) {
                resultLabel.Text = "请至少选择一条目标路线。";
                resultLabel.ForeColor = Color.FromArgb(180, 40, 0);
                okButton.Enabled = false;
            }
            else {
                resultLabel.Text = string.Format("将统一 {0} 条路线的检查点说明排版。", selectedCount);
                resultLabel.ForeColor = SystemColors.ControlText;
                okButton.Enabled = true;
            }

            LayoutFooter();
        }
    }
}
