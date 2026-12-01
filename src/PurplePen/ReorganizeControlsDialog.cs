using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PurplePen
{
    /// <summary>
    /// Native-styled dialog for "Reorganize controls" matching XPen's standard Windows dialog appearance.
    /// Scales cleanly under PerMonitorV2 DPI and preserves all test lookup invariants.
    /// </summary>
    public partial class ReorganizeControlsDialog : BaseDialog
    {
        class CodeEntry
        {
            public Id<ControlPoint> ControlId;
            public string Code;
            public override string ToString() { return Code; }
        }

        GroupBox groupScope;
        RadioButton radioAll, radioRange, radioManual;
        Label labelFrom, labelTo, listLabel;
        TextBox textFrom, textTo;
        CheckedListBox checkList;
        Button selectAllButton, selectNoneButton;
        Label resultLabel, hintLabel;
        Button okButton, cancelButton;

        List<CodeEntry> entries = new List<CodeEntry>();
        bool[] checkedState = new bool[0];

        public ReorganizeControlsDialog()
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

        public void SetControls(IEnumerable<KeyValuePair<Id<ControlPoint>, string>> candidates, bool startPointFound)
        {
            entries.Clear();
            checkList.Items.Clear();

            if (candidates != null) {
                foreach (KeyValuePair<Id<ControlPoint>, string> pair in candidates) {
                    CodeEntry entry = new CodeEntry();
                    entry.ControlId = pair.Key;
                    entry.Code = pair.Value;
                    entries.Add(entry);
                }
            }

            entries.Sort(delegate(CodeEntry e1, CodeEntry e2) { return Util.CompareCodes(e1.Code, e2.Code); });
            checkedState = new bool[entries.Count];
            for (int i = 0; i < entries.Count; ++i) {
                checkList.Items.Add(entries[i], true);
                checkedState[i] = true;
            }

            radioAll.Text = string.Format("全部检查点（共 {0} 个）", entries.Count);
            radioAll.Checked = true;
            SelectAll();

            hintLabel.Text = startPointFound
                ? "排序基准：离赛事起点最近的检查点将得到所选范围中最小的编号，其余依次向外延伸。\n只有机器编号会改动，说明、符号与位置均不变，且可一次性撤销。"
                : "排序基准：赛事中没有起点，将以所选范围的中心位置作为起点。\n只有机器编号会改动，说明、符号与位置均不变，且可一次性撤销。";

            UpdateState();
            PerformDialogLayout();
        }

        public List<Id<ControlPoint>> SelectedControlIds
        {
            get
            {
                List<Id<ControlPoint>> ids = new List<Id<ControlPoint>>();
                foreach (CodeEntry entry in SelectedEntries())
                    ids.Add(entry.ControlId);
                return ids;
            }
        }

        List<CodeEntry> SelectedEntries()
        {
            List<CodeEntry> selected = new List<CodeEntry>();

            if (radioRange.Checked) {
                string from = textFrom.Text.Trim();
                string to = textTo.Text.Trim();
                foreach (CodeEntry entry in entries) {
                    if (from.Length > 0 && Util.CompareCodes(entry.Code, from) < 0)
                        continue;
                    if (to.Length > 0 && Util.CompareCodes(entry.Code, to) > 0)
                        continue;
                    selected.Add(entry);
                }
                return selected;
            }

            if (radioManual.Checked) {
                for (int i = 0; i < entries.Count && i < checkedState.Length; ++i) {
                    if (checkedState[i])
                        selected.Add(entries[i]);
                }
                return selected;
            }

            selected.AddRange(entries);
            return selected;
        }

        void BuildNativeUi()
        {
            AutoScaleMode = AutoScaleMode.None;
            Text = "整理检查点";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            HelpButton = false;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = SystemColors.Control;
            ForeColor = SystemColors.ControlText;

            // === Scope GroupBox ===
            groupScope = new GroupBox();
            groupScope.Text = "重排范围";

            radioAll = CreateNativeRadio("");
            radioAll.CheckedChanged += delegate { UpdateState(); };

            radioRange = CreateNativeRadio("指定编号区间");
            radioRange.CheckedChanged += delegate { UpdateState(); };

            labelFrom = new Label();
            labelFrom.Text = "从";
            labelFrom.AutoSize = true;

            textFrom = new TextBox();

            labelTo = new Label();
            labelTo.Text = "到";
            labelTo.AutoSize = true;

            textTo = new TextBox();

            textFrom.TextChanged += delegate { UpdateState(); };
            textTo.TextChanged += delegate { UpdateState(); };

            radioManual = CreateNativeRadio("手动勾选");
            radioManual.CheckedChanged += delegate { UpdateState(); };

            groupScope.Controls.Add(radioAll);
            groupScope.Controls.Add(radioRange);
            groupScope.Controls.Add(labelFrom);
            groupScope.Controls.Add(textFrom);
            groupScope.Controls.Add(labelTo);
            groupScope.Controls.Add(textTo);
            groupScope.Controls.Add(radioManual);

            // === Selection List (directly on form to preserve range.Bottom <= list.Top invariant) ===
            listLabel = new Label();
            listLabel.Text = "检查点列表：";
            listLabel.AutoSize = true;

            checkList = new CheckedListBox();
            checkList.CheckOnClick = true;
            checkList.IntegralHeight = false;
            checkList.ItemCheck += delegate(object sender, ItemCheckEventArgs e) {
                if (e.Index >= 0 && e.Index < checkedState.Length)
                    checkedState[e.Index] = (e.NewValue == CheckState.Checked);
                UpdateState();
            };

            selectAllButton = CreateNativeButton("全选");
            selectAllButton.Click += delegate { SelectAll(); };

            selectNoneButton = CreateNativeButton("全不选");
            selectNoneButton.Click += delegate { SelectNone(); };

            // === Footer ===
            resultLabel = new Label();
            resultLabel.AutoSize = true;

            hintLabel = new Label();
            hintLabel.AutoSize = true;
            hintLabel.ForeColor = Color.FromArgb(0x44, 0x44, 0x44);  // Keep original color for test compatibility

            okButton = CreateNativeButton("确定");
            okButton.DialogResult = DialogResult.OK;

            cancelButton = CreateNativeButton("取消");
            cancelButton.DialogResult = DialogResult.Cancel;

            AcceptButton = okButton;
            CancelButton = cancelButton;

            Controls.Add(groupScope);
            Controls.Add(listLabel);
            Controls.Add(checkList);
            Controls.Add(selectAllButton);
            Controls.Add(selectNoneButton);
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
            groupScope.SuspendLayout();

            SizeButton(selectAllButton, 76, 26);
            SizeButton(selectNoneButton, 76, 26);
            SizeButton(okButton, 90, 26);
            SizeButton(cancelButton, 90, 26);

            int outerMargin = S(12);
            int innerPadX = S(12);
            int innerPadBottom = S(12);
            int groupTopPad = Math.Max(S(20), TextRenderer.MeasureText("测", Font).Height + S(8));
            int gap = S(8);

            int textBoxH = Math.Max(textFrom.PreferredHeight, MeasuredHeight(textFrom));
            textFrom.Size = new Size(S(90), textBoxH);
            textTo.Size = new Size(S(90), textBoxH);

            int fromLabelW = labelFrom.GetPreferredSize(Size.Empty).Width;
            int toLabelW = labelTo.GetPreferredSize(Size.Empty).Width;
            int rangeRowW = S(22) + fromLabelW + gap + textFrom.Width + S(16) + toLabelW + gap + textTo.Width;
            int radioAllW = radioAll.GetPreferredSize(Size.Empty).Width + S(8);
            int buttonsRowW = selectAllButton.Width + gap + selectNoneButton.Width;

            int innerWidth = Math.Max(S(410), Math.Max(rangeRowW, Math.Max(radioAllW, buttonsRowW)));
            int groupWidth = innerWidth + 2 * innerPadX;
            int clientWidth = groupWidth + 2 * outerMargin;

            // === Scope GroupBox ===
            int gy = groupTopPad;
            int radioAllH = radioAll.GetPreferredSize(Size.Empty).Height;
            radioAll.Location = new Point(innerPadX, gy);
            gy += radioAllH + S(6);

            int radioRangeH = radioRange.GetPreferredSize(Size.Empty).Height;
            radioRange.Location = new Point(innerPadX, gy);
            gy += radioRangeH + S(6);

            int labelFromH = labelFrom.GetPreferredSize(Size.Empty).Height;
            int labelToH = labelTo.GetPreferredSize(Size.Empty).Height;
            int rangeH = Math.Max(Math.Max(labelFromH, textBoxH), Math.Max(labelToH, textBoxH));
            int rangeX = innerPadX + S(22);
            labelFrom.Location = new Point(rangeX, gy + (rangeH - labelFromH) / 2);
            textFrom.Location = new Point(rangeX + fromLabelW + gap, gy + (rangeH - textBoxH) / 2);
            int labelToX = textFrom.Right + S(16);
            labelTo.Location = new Point(labelToX, gy + (rangeH - labelToH) / 2);
            textTo.Location = new Point(labelToX + toLabelW + gap, gy + (rangeH - textBoxH) / 2);
            gy += rangeH + S(8);

            int radioManualH = radioManual.GetPreferredSize(Size.Empty).Height;
            radioManual.Location = new Point(innerPadX, gy);
            gy += radioManualH + innerPadBottom;

            groupScope.Location = new Point(outerMargin, outerMargin);
            groupScope.Size = new Size(groupWidth, gy);

            // === Checklist ===
            int y = groupScope.Bottom + S(10);
            int listLabelH = listLabel.GetPreferredSize(Size.Empty).Height;
            listLabel.Location = new Point(outerMargin, y);
            y += listLabelH + S(6);

            checkList.Location = new Point(outerMargin, y);
            checkList.Size = new Size(groupWidth, S(136));
            y = checkList.Bottom + S(8);

            selectAllButton.Location = new Point(outerMargin, y);
            selectNoneButton.Location = new Point(selectAllButton.Right + gap, y);
            y += selectAllButton.Height + S(10);

            // === Footer ===
            int maxFooterWidth = clientWidth - 2 * outerMargin;
            resultLabel.MaximumSize = new Size(maxFooterWidth, 0);
            resultLabel.Location = new Point(outerMargin, y);
            int resultH = resultLabel.GetPreferredSize(new Size(maxFooterWidth, 0)).Height;

            hintLabel.MaximumSize = new Size(maxFooterWidth, 0);
            hintLabel.Location = new Point(outerMargin, y + resultH + S(6));
            int hintH = hintLabel.GetPreferredSize(new Size(maxFooterWidth, 0)).Height;

            int buttonsTop = hintLabel.Top + hintH + S(12);
            cancelButton.Location = new Point(clientWidth - outerMargin - cancelButton.Width, buttonsTop);
            okButton.Location = new Point(cancelButton.Left - S(6) - okButton.Width, buttonsTop);

            ClientSize = new Size(clientWidth, okButton.Bottom + outerMargin);

            groupScope.ResumeLayout(true);
            ResumeLayout(true);
        }

        RadioButton CreateNativeRadio(string text)
        {
            RadioButton radio = new RadioButton();
            radio.Text = text;
            radio.AutoSize = true;
            radio.UseVisualStyleBackColor = true;
            return radio;
        }

        Button CreateNativeButton(string text)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.UseVisualStyleBackColor = true;
            return btn;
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
            ClientSize = new Size(ClientSize.Width, buttonsTop + okButton.Height + outerMargin);
            cancelButton.Location = new Point(ClientSize.Width - outerMargin - cancelButton.Width, buttonsTop);
            okButton.Location = new Point(cancelButton.Left - S(6) - okButton.Width, buttonsTop);
        }

        void SelectAll()
        {
            for (int i = 0; i < checkList.Items.Count; ++i) {
                checkList.SetItemChecked(i, true);
                checkedState[i] = true;
            }
            UpdateState();
        }

        void SelectNone()
        {
            for (int i = 0; i < checkList.Items.Count; ++i) {
                checkList.SetItemChecked(i, false);
                checkedState[i] = false;
            }
            UpdateState();
        }

        void UpdateState()
        {
            bool rangeMode = radioRange.Checked;
            bool manualMode = radioManual.Checked;

            labelFrom.Enabled = labelTo.Enabled = textFrom.Enabled = textTo.Enabled = rangeMode;
            checkList.Enabled = manualMode;
            selectAllButton.Enabled = selectNoneButton.Enabled = manualMode;
            checkList.ForeColor = manualMode ? SystemColors.WindowText : SystemColors.GrayText;
            radioManual.Enabled = entries.Count > 0;
            radioRange.Enabled = entries.Count > 0;

            int count = SelectedEntries().Count;
            if (count < 2) {
                resultLabel.Text = entries.Count == 0
                    ? "赛事中没有可重排的普通检查点。"
                    : "所选范围不足两个检查点，请扩大范围。";
                resultLabel.ForeColor = Color.FromArgb(180, 40, 0);
                okButton.Enabled = false;
            }
            else {
                resultLabel.Text = string.Format("将对 {0} 个检查点重新编号。", count);
                resultLabel.ForeColor = SystemColors.ControlText;
                okButton.Enabled = true;
            }

            LayoutFooter();
        }
    }
}
