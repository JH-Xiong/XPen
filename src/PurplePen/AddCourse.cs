/* Copyright (c) 2006-2008, Peter Golde
 * All rights reserved.
 * 
 * Redistribution and use in source and binary forms, with or without 
 * modification, are permitted provided that the following conditions are 
 * met:
 * 
 * 1. Redistributions of source code must retain the above copyright
 * notice, this list of conditions and the following disclaimer.
 * 
 * 2. Redistributions in binary form must reproduce the above copyright
 * notice, this list of conditions and the following disclaimer in the
 * documentation and/or other materials provided with the distribution.
 * 
 * 3. Neither the name of Peter Golde, nor "Purple Pen", nor the names
 * of its contributors may be used to endorse or promote products
 * derived from this software without specific prior written permission.
 * 
 * THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND
 * CONTRIBUTORS "AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES,
 * INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF
 * MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
 * DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR
 * CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
 * SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING,
 * BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
 * SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS
 * INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY,
 * WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING
 * NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE
 * USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY
 * OF SUCH DAMAGE.
 */

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Linq;
using System.Windows.Forms;
using System.Diagnostics;

namespace PurplePen
{
    partial class AddCourse: OkCancelDialog
    {
        float printScale;
        float climb;
        float? length;
        object[] labelKindItems;
        TeamHintBanner teamHintBanner;
        int currentTeamHintExtraHeight;

        public AddCourse()
        {
            InitializeComponent();
            courseKindCombo.Items.Add("团队赛");

            teamHintBanner = new TeamHintBanner();
            teamHintBanner.Visible = false;
            teamHintBanner.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(teamHintBanner);

            labelKindItems =  new object[labelKindCombo.Items.Count];
            for (int i = 0; i < labelKindItems.Length; ++i) {
                labelKindItems[i] = labelKindCombo.Items[i];
            }

            okButton.Enabled = false;           // disable until typed into
            descKindCombo.SelectedIndex = 0;
            courseKindCombo.SelectedIndex = 0;
            labelKindCombo.SelectedIndex = 0;
            scoreColumnCombo.SelectedIndex = 2;
            Length = null;
            CourseKindChanged();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UpdateTeamHintVisibility();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            UpdateTeamHintVisibility();
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            if (e.DeviceDpiOld > 0)
                currentTeamHintExtraHeight = (int)Math.Round(currentTeamHintExtraHeight * (double)e.DeviceDpiNew / e.DeviceDpiOld);
            UpdateTeamHintVisibility();
        }

        public void SetTitle(string titleText)
        {
            this.Text = titleText;
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool CanChangeCourseKind
        {
            get { return courseKindCombo.Enabled; }
            set { courseKindCombo.Enabled = value; }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public float PrintScale
        {
            get { return printScale; }
            set
            {
                printScale = value;
                this.scaleCombo.Text = printScale.ToString();
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public float Climb
        {
            get { return climb; }
            set
            {
                if (value < 0)
                    climbTextBox.Text = "";
                else
                    climbTextBox.Text = value.ToString();
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public float? Length
        {
            get { return length; }
            set
            {
                if (value.HasValue)
                    lengthTextBox.Text = string.Format("{0:0.0##}", value.Value / 1000F);  // Convert from meters to km.
                else
                    lengthTextBox.Text = MiscText.AutomaticLength;
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string CourseName
        {
            get { return nameTextBox.Text; }
            set
            {
                nameTextBox.Text = value;
            }
        }

        // Secondary title uses vertical bar for new line.
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string SecondaryTitle
        {
            get {
                if (secondaryTitleTextBox.Text == "")
                    return null;
                else
                    return secondaryTitleTextBox.Text.Replace("\r\n", "|"); 
            }
            set
            {
                if (value == null)
                    secondaryTitleTextBox.Text = "";
                else
                    secondaryTitleTextBox.Text = value.Replace("|", "\r\n");
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public CourseKind CourseKind
        {
            get
            {
                switch (courseKindCombo.SelectedIndex) {
                case 0:
                    return CourseKind.Normal;
                case 1:
                    return CourseKind.Score;
                case 2:
                    return CourseKind.Team;
                default:
                    Debug.Fail("Bad course kind???");
                    return CourseKind.Normal;
                }
            }

            set
            {
                switch (value) {
                case CourseKind.Normal:
                    courseKindCombo.SelectedIndex = 0; break;
                case CourseKind.Score:
                    courseKindCombo.SelectedIndex = 1; break;
                case CourseKind.Team:
                    courseKindCombo.SelectedIndex = 2; break;
                }

                CourseKindChanged();
            }
        }


        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public ControlLabelKind ControlLabelKind
        {
            get
            {
                switch (this.labelKindCombo.SelectedIndex)
                {
                    case 0:
                        return ControlLabelKind.Sequence;
                    case 1:
                        return ControlLabelKind.Code;
                    case 2:
                        return ControlLabelKind.SequenceAndCode;
                    case 3:
                        return ControlLabelKind.SequenceAndScore;
                    case 4:
                        return ControlLabelKind.CodeAndScore;
                    case 5:
                        return ControlLabelKind.Score;
                    default:
                        Debug.Fail("Bad control label kind???");
                        return ControlLabelKind.Sequence;
                }
            }

            set
            {
                switch (value)
                {
                    case ControlLabelKind.Sequence:
                        labelKindCombo.SelectedIndex = 0; break;
                    case ControlLabelKind.Code:
                        labelKindCombo.SelectedIndex = 1; break;
                    case ControlLabelKind.SequenceAndCode:
                        labelKindCombo.SelectedIndex = 2; break;
                    case ControlLabelKind.SequenceAndScore:
                        labelKindCombo.SelectedIndex = 3; break;
                    case ControlLabelKind.CodeAndScore:
                        labelKindCombo.SelectedIndex = 4; break;
                    case ControlLabelKind.Score:
                        labelKindCombo.SelectedIndex = 5; break;
                }
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public DescriptionKind DescKind
        {
            get
            {
                switch (descKindCombo.SelectedIndex) {
                case 0:
                    return DescriptionKind.Symbols;
                case 1:
                    return DescriptionKind.Text;
                case 2:
                    return DescriptionKind.SymbolsAndText;
                default:
                    Debug.Fail("Bad desc kind???");
                    return DescriptionKind.Symbols;
                }
            }

            set
            {
                switch (value) {
                case DescriptionKind.Symbols:
                    descKindCombo.SelectedIndex = 0; break;
                case DescriptionKind.Text:
                    descKindCombo.SelectedIndex = 1; break;
                case DescriptionKind.SymbolsAndText:
                    descKindCombo.SelectedIndex = 2; break;
                }
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int FirstControlOrdinal
        {
            get
            {
                return (int)firstControlUpDown.Value;
            }
            set
            {
                firstControlUpDown.Value = value;
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public int ScoreColumn 
        {
            get {
                if (CourseKind == CourseKind.Score) {
                    switch (scoreColumnCombo.SelectedIndex) {
                        case 0: return 0; // column A
                        case 1: return 1; // column B
                        case 2: return 7; // column H
                        default: return -1; // None
                    }
                }
                else { 
                    return -1; // None;
                }
            }
            set {
                if (CourseKind == CourseKind.Score) {
                    switch (value) {
                        case 0: scoreColumnCombo.SelectedIndex = 0; break;
                        case 1: scoreColumnCombo.SelectedIndex = 1; break;
                        case 7: scoreColumnCombo.SelectedIndex = 2; break;
                        default: scoreColumnCombo.SelectedIndex = 3; break;
                    }
                }
            }
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool HideFromReports {
            get {
                return hideFromReportsCheckBox.Checked;
            }
            set {
                hideFromReportsCheckBox.Checked = value;
            }
        }

        // Initialize the available print scales from the map scale.
        public void InitializePrintScales(float mapScale)
        {
            // Initialize the map scale box.
            foreach (int scale in Util.PrintScaleList(mapScale))
                this.scaleCombo.Items.Add(scale);
        }

        private void nameTextBox_TextChanged(object sender, EventArgs e)
        {
            // Enable OK only if there is a text in the name.
            okButton.Enabled = (nameTextBox.Text != "");
        }

        protected override bool OkButtonClicked()
        {
            // Validate scale.
            float enteredScale;
            if (! float.TryParse(scaleCombo.Text, out enteredScale) || enteredScale < 100 || enteredScale > 100000)
            {
                MessageBox.Show(this, MiscText.BadScale, MiscText.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1);
                scaleCombo.Focus();
                return false;
            }
            else {
                printScale = enteredScale;
            }

            // Validate climb.
            float enteredClimb;
            if (climbTextBox.Text == "") {
                climb = -1;
            }
            else if (!float.TryParse(climbTextBox.Text, out enteredClimb) || enteredClimb < 0 || enteredClimb > 9999) {
                MessageBox.Show(this, MiscText.BadClimb, MiscText.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1);
                climbTextBox.Focus();
                return false;
            }
            else {
                climb = enteredClimb;
            }

            // Validate length.
            float enteredLength;
            if (lengthTextBox.Text == "" || string.Compare(lengthTextBox.Text, MiscText.AutomaticLength, StringComparison.CurrentCultureIgnoreCase) == 0) {
                length = null;
            }
            else if (!float.TryParse(lengthTextBox.Text, out enteredLength) || enteredLength <= 0 || enteredLength >= 100) {
                MessageBox.Show(this, MiscText.BadLength, MiscText.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1);
                lengthTextBox.Focus();
                return false;
            }
            else {
                length = enteredLength * 1000;  // Convert from km to meters.
            }

            return true;
        }

        private void courseKindCombo_SelectionChangeCommitted(object sender, EventArgs e) {
            CourseKindChanged();
        }

        private void CourseKindChanged() {
            bool enableScoreControls = (CourseKind == CourseKind.Score);
            scoreColumnLabel.Visible = scoreColumnCombo.Visible = enableScoreControls;
            lengthLabel.Visible = lengthTextBox.Visible = kmSuffix.Visible = !enableScoreControls;
            climbLabel.Visible = climbTextBox.Visible = metersSuffix.Visible = !enableScoreControls;

            // Only show the label kinds for the given kind.
            SetLabelKindLength((CourseKind == CourseKind.Score) ? 6 : 3);
            UpdateTeamHintVisibility();
        }

        int ScalePx(int logicalPx)
        {
            float scale = (DeviceDpi > 0) ? (DeviceDpi / 96.0F) : 1.0F;
            return (int)Math.Round(logicalPx * scale);
        }

        void UpdateTeamHintVisibility()
        {
            if (teamHintBanner == null)
                return;

            bool showTeamHint = (CourseKind == CourseKind.Team);
            int targetExtraHeight = 0;

            if (showTeamHint) {
                int bannerX = secondaryTitleGroup.Left;
                int bannerW = secondaryTitleGroup.Width;
                int bannerY = tableLayoutPanel1.Bottom + ScalePx(6);
                int bannerH = teamHintBanner.CalculatePreferredHeight(bannerW);
                teamHintBanner.Bounds = new Rectangle(bannerX, bannerY, bannerW, bannerH);
                teamHintBanner.Visible = true;

                int baseSecondaryTop = secondaryTitleGroup.Top - currentTeamHintExtraHeight;
                int desiredSecondaryTop = teamHintBanner.Bottom + ScalePx(10);
                targetExtraHeight = Math.Max(0, desiredSecondaryTop - baseSecondaryTop);
            }
            else {
                teamHintBanner.Visible = false;
                targetExtraHeight = 0;
            }

            int delta = targetExtraHeight - currentTeamHintExtraHeight;
            if (delta != 0) {
                SuspendLayout();
                secondaryTitleGroup.Top += delta;
                groupBox1.Top += delta;
                ClientSize = new Size(ClientSize.Width, ClientSize.Height + delta);
                currentTeamHintExtraHeight = targetExtraHeight;
                ResumeLayout(true);
            }
        }

        sealed class TeamHintBanner : Control
        {
            const string TitleText = "团队赛自由点提示";
            const string BodyText = "添加检查点时按住 Shift 键点击地图，即可添加自由点（无需按顺序打卡）。";

            public TeamHintBanner()
            {
                DoubleBuffered = true;
                ResizeRedraw = true;
                TabStop = false;
                Font = SystemFonts.MessageBoxFont;
            }

            float DpiScale
            {
                get { return (DeviceDpi > 0) ? (DeviceDpi / 96.0F) : 1.0F; }
            }

            int S(int logicalPx)
            {
                return (int)Math.Round(logicalPx * DpiScale);
            }

            public int CalculatePreferredHeight(int totalWidth)
            {
                int padX = S(12);
                int padY = S(9);
                int iconSize = S(16);
                int iconGap = S(10);
                int textWidth = Math.Max(S(100), totalWidth - padX * 2 - iconSize - iconGap);

                using (Font titleFont = new Font(Font, FontStyle.Bold)) {
                    Size titleSize = TextRenderer.MeasureText(TitleText, titleFont,
                        new Size(textWidth, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                    Size bodySize = TextRenderer.MeasureText(BodyText, Font,
                        new Size(textWidth, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                    return padY * 2 + titleSize.Height + S(3) + bodySize.Height;
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
                if (rect.Width <= 0 || rect.Height <= 0)
                    return;

                int radius = S(4);
                using (GraphicsPath path = CreateRoundedRect(rect, radius)) {
                    using (SolidBrush bgBrush = new SolidBrush(Color.FromArgb(240, 246, 253)))
                        g.FillPath(bgBrush, path);
                    using (Pen borderPen = new Pen(Color.FromArgb(186, 212, 238), 1))
                        g.DrawPath(borderPen, path);
                }

                int padX = S(12);
                int padY = S(9);
                int iconSize = S(16);
                int iconGap = S(10);

                Rectangle iconRect = new Rectangle(padX, padY + S(1), iconSize, iconSize);
                using (SolidBrush iconBrush = new SolidBrush(Color.FromArgb(0, 103, 192)))
                    g.FillEllipse(iconBrush, iconRect);

                using (Font glyphFont = new Font(Font.FontFamily, Math.Max(8F, Font.SizeInPoints - 0.5F), FontStyle.Bold)) {
                    TextRenderer.DrawText(g, "i", glyphFont, iconRect, Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }

                int textLeft = padX + iconSize + iconGap;
                int textWidth = Math.Max(S(80), Width - textLeft - padX);
                using (Font titleFont = new Font(Font, FontStyle.Bold)) {
                    Size titleSize = TextRenderer.MeasureText(TitleText, titleFont,
                        new Size(textWidth, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                    Rectangle titleRect = new Rectangle(textLeft, padY, textWidth, titleSize.Height);
                    TextRenderer.DrawText(g, TitleText, titleFont, titleRect, Color.FromArgb(22, 60, 102),
                        TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);

                    int bodyTop = titleRect.Bottom + S(3);
                    Rectangle bodyRect = new Rectangle(textLeft, bodyTop, textWidth, Math.Max(0, Height - bodyTop - padY));
                    TextRenderer.DrawText(g, BodyText, Font, bodyRect, Color.FromArgb(40, 52, 66),
                        TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                }
            }

            static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
            {
                GraphicsPath path = new GraphicsPath();
                int d = radius * 2;
                if (bounds.Width < d || bounds.Height < d || radius <= 0) {
                    path.AddRectangle(bounds);
                    return path;
                }
                path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
                path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
                path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
                path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
                return path;
            }
        }

        private void SetLabelKindLength(int l)
        {
            int index = labelKindCombo.SelectedIndex;

            labelKindCombo.Items.Clear();
            for (int i = 0; i < l; ++i) {
                labelKindCombo.Items.Add(labelKindItems[i]);
            }

            labelKindCombo.SelectedIndex = (index < l) ? index : 0;
        }

        private void scoreColumnCombo_SelectionChangeCommitted(object sender, EventArgs e) {
            // Column A as Score Column means we need to display only codes, since there are no sequence numbers on the description.
            if (ScoreColumn == 0 &&
                (ControlLabelKind == ControlLabelKind.Sequence || ControlLabelKind == ControlLabelKind.SequenceAndCode || ControlLabelKind == ControlLabelKind.SequenceAndScore))
            {
                ControlLabelKind = ControlLabelKind.Code;
            }
        }

        private void labelKindCombo_SelectionChangeCommitted(object sender, EventArgs e) {
            // Any seeting with sequence is incompatible with column A as score column.
            if ((ControlLabelKind == ControlLabelKind.Sequence || ControlLabelKind == ControlLabelKind.SequenceAndCode || ControlLabelKind == ControlLabelKind.SequenceAndScore) && ScoreColumn == 0)
                ScoreColumn = 1;
        }
    }
}