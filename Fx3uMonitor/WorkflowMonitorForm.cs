using System.Drawing.Drawing2D;
using Fx3uMonitor.Automation;

namespace Fx3uMonitor;

/// <summary>
/// 官方 SFC 動作流程圖即時反白視窗：
/// 完整呈現「工作模式動作流程 (1~13, 4', #)」與「急停及復歸流程 (22~25)」，
/// 程式執行至哪一步序時，該步驟方框即刻高亮反白。
/// </summary>
public sealed class WorkflowMonitorForm : Form
{
    private readonly Panel _pnlBanner;
    private readonly Label _lblBannerMode;
    private readonly Label _lblBannerStep;
    private readonly Label _lblBannerDetail;

    private readonly SfcDiagramCanvas _canvas;

    private readonly TextBox _txtActionLog;
    private readonly Button _btnCopyLog;
    private readonly Button _btnClearLog;

    private MachineState? _lastLoggedState;
    private string? _lastLoggedMessage;

    public WorkflowMonitorForm()
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "機丙第三題 — 官方 SFC 動作流程圖即時反白監控 (步序 1~13 / 22~25)";
        Size = new Size(1060, 920);
        MinimumSize = new Size(920, 740);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(241, 245, 249);
        Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular);

        // ===== 1. 頂部即時狀態橫幅 =====
        _pnlBanner = new Panel
        {
            Dock = DockStyle.Top,
            Height = 86,
            BackColor = Color.FromArgb(30, 41, 59),
            Padding = new Padding(14, 8, 14, 8)
        };

        _lblBannerMode = new Label
        {
            Text = "目前執行模式：尚未啟動自動控制",
            Location = new Point(14, 8),
            AutoSize = true,
            ForeColor = Color.FromArgb(148, 163, 184),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };

        _lblBannerStep = new Label
        {
            Text = "▶ 目前步序：等待主視窗啟動自動控制",
            Location = new Point(14, 30),
            Size = new Size(1000, 26),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            ForeColor = Color.White,
            Font = new Font("Microsoft JhengHei UI", 11.5F, FontStyle.Bold)
        };

        _lblBannerDetail = new Label
        {
            Text = "提示：下方為機丙第三題官方 SFC 動作流程圖，程式跑到哪一個步驟時，該步驟將自動高亮反白。",
            Location = new Point(14, 58),
            Size = new Size(1000, 20),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            ForeColor = Color.FromArgb(226, 232, 240),
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Regular)
        };

        _pnlBanner.Controls.AddRange([_lblBannerMode, _lblBannerStep, _lblBannerDetail]);

        // ===== 2. 底部動作流程 Log 區（可一鍵複製） =====
        var grpActionLog = new GroupBox
        {
            Text = "動作流程 Log（記錄步序切換、方向計數 k 與當下 X/Y 感測器數值，可一鍵複製）",
            Dock = DockStyle.Bottom,
            Height = 148,
            Padding = new Padding(10, 4, 10, 8),
            BackColor = Color.White,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };

        var logToolbar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 28
        };

        _txtActionLog = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            BackColor = Color.FromArgb(15, 23, 42),
            ForeColor = Color.FromArgb(226, 232, 240),
            Font = new Font("Consolas", 8.8F, FontStyle.Regular)
        };

        _btnCopyLog = new Button
        {
            Text = "複製全部 Log",
            Dock = DockStyle.Left,
            Width = 112,
            BackColor = Color.FromArgb(37, 99, 235),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        _btnCopyLog.FlatAppearance.BorderSize = 0;
        _btnCopyLog.Click += (_, _) =>
        {
            if (!string.IsNullOrEmpty(_txtActionLog.Text))
            {
                Clipboard.SetText(_txtActionLog.Text);
                _btnCopyLog.Text = "已複製！";
                var resetTimer = new System.Windows.Forms.Timer { Interval = 1200 };
                resetTimer.Tick += (_, _) =>
                {
                    resetTimer.Stop();
                    resetTimer.Dispose();
                    if (!IsDisposed)
                    {
                        _btnCopyLog.Text = "複製全部 Log";
                    }
                };
                resetTimer.Start();
            }
        };

        _btnClearLog = new Button
        {
            Text = "清除 Log",
            Dock = DockStyle.Right,
            Width = 84,
            Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Regular)
        };
        _btnClearLog.Click += (_, _) => _txtActionLog.Clear();

        logToolbar.Controls.Add(_btnCopyLog);
        logToolbar.Controls.Add(_btnClearLog);

        grpActionLog.Controls.Add(_txtActionLog);
        grpActionLog.Controls.Add(logToolbar);

        // ===== 3. 中間官方 SFC 動作流程圖畫布（支援捲軸與即時反白） =====
        var scrollHost = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Color.White,
            Padding = new Padding(8)
        };

        _canvas = new SfcDiagramCanvas
        {
            Location = new Point(8, 8),
            Size = new Size(980, 960)
        };
        scrollHost.Controls.Add(_canvas);

        Controls.Add(scrollHost);
        Controls.Add(grpActionLog);
        Controls.Add(_pnlBanner);
    }

    public void UpdateProgress(bool autoEnabled, PanelInputs currentPanel, Mech03Snapshot? snapshot, bool[]? currentX = null, bool[]? currentY = null)
    {
        if (IsDisposed)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(() => UpdateProgress(autoEnabled, currentPanel, snapshot, currentX, currentY));
            return;
        }

        if (!autoEnabled || snapshot is null)
        {
            _lastLoggedState = null;
            _lastLoggedMessage = null;
            _pnlBanner.BackColor = Color.FromArgb(51, 65, 85);
            _lblBannerMode.Text = "目前執行模式：尚未啟動自動控制";
            _lblBannerStep.Text = "▶ 目前步序：請於主視窗啟動「機丙第三題自動控制」";
            _lblBannerDetail.Text = "啟動後，下方官方 SFC 流程圖將即時反白目前執行中的步序。";
            _canvas.SetActiveState(null, 0, 0);
            return;
        }

        AppendActionLogIfChanged(snapshot, currentPanel, currentX, currentY);

        bool isTuningPause = snapshot.State is MachineState.Step05_TuningPause or MachineState.Step10_TuningPause;

        if (snapshot.State == MachineState.Step22_EmergencyStop)
        {
            _pnlBanner.BackColor = Color.FromArgb(185, 28, 28);
            _lblBannerMode.Text = "⚠ 緊急停止狀態 (步序 22)";
            _lblBannerStep.Text = $"▶ {snapshot.StateDisplayName}";
        }
        else if (isTuningPause)
        {
            _pnlBanner.BackColor = Color.FromArgb(180, 83, 9);
            _lblBannerMode.Text = $"目前模式：{Mech03Controller.GetSubModeName(snapshot.ActiveWorkSubMode)}（# 調機暫停）";
            _lblBannerStep.Text = $"⏸ {snapshot.StateDisplayName}";
        }
        else if (snapshot.State is MachineState.Step01_Standby or MachineState.Step25_HomingComplete)
        {
            _pnlBanner.BackColor = Color.FromArgb(21, 128, 61);
            _lblBannerMode.Text = $"目前模式：{currentPanel.MainMode} / {Mech03Controller.GetSubModeName(currentPanel.WorkSubMode)}";
            _lblBannerStep.Text = $"✔ {snapshot.StateDisplayName}（完成：{snapshot.CompletedCycles}/{snapshot.TargetCycles}）";
        }
        else
        {
            _pnlBanner.BackColor = Color.FromArgb(29, 78, 216);
            _lblBannerMode.Text = $"目前模式：{Mech03Controller.GetSubModeName(snapshot.ActiveWorkSubMode)}（計數器 k={snapshot.DirectionPulseK}，完成：{snapshot.CompletedCycles}/{snapshot.TargetCycles}）";
            _lblBannerStep.Text = $"▶ {snapshot.StateDisplayName}";
        }

        _lblBannerDetail.Text = snapshot.StatusMessage;
        _canvas.SetActiveState(snapshot.State, snapshot.DirectionPulseK, snapshot.CompletedCycles);
    }

    private void AppendActionLogIfChanged(Mech03Snapshot snapshot, PanelInputs panel, bool[]? x, bool[]? y)
    {
        if (!string.IsNullOrWhiteSpace(snapshot.DirectionDecisionLog))
        {
            _txtActionLog.AppendText($"[{DateTime.Now:HH:mm:ss.fff}] ========================================{Environment.NewLine}");
            _txtActionLog.AppendText($"[{DateTime.Now:HH:mm:ss.fff}] {snapshot.DirectionDecisionLog}{Environment.NewLine}");
            _txtActionLog.AppendText($"[{DateTime.Now:HH:mm:ss.fff}] ========================================{Environment.NewLine}");
            _txtActionLog.SelectionStart = _txtActionLog.TextLength;
            _txtActionLog.ScrollToCaret();
        }

        bool stateChanged = _lastLoggedState != snapshot.State;
        bool importantMsgChanged = !stateChanged
            && _lastLoggedMessage != snapshot.StatusMessage
            && !snapshot.StatusMessage.Contains("剩餘", StringComparison.Ordinal);

        if (!stateChanged && !importantMsgChanged)
        {
            return;
        }

        string prevCode = _lastLoggedState.HasValue ? Mech03Controller.GetSfcStepCode(_lastLoggedState.Value) : "START";
        _lastLoggedState = snapshot.State;
        _lastLoggedMessage = snapshot.StatusMessage;

        string xSummary = x is { Length: >= 16 }
            ? $"X0={(x[0] ? 1 : 0)} X1={(x[1] ? 1 : 0)} X2={(x[2] ? 1 : 0)} X3={(x[3] ? 1 : 0)} X4={(x[4] ? 1 : 0)} X5={(x[5] ? 1 : 0)} X6={(x[6] ? 1 : 0)} X7={(x[7] ? 1 : 0)} X10={(x[8] ? 1 : 0)}"
            : "X=N/A";

        string ySummary = y is { Length: >= 16 }
            ? $"Y0={(y[0] ? 1 : 0)} Y3={(y[3] ? 1 : 0)} Y4={(y[4] ? 1 : 0)} Y5={(y[5] ? 1 : 0)} Y6={(y[6] ? 1 : 0)} Y7={(y[7] ? 1 : 0)} RL={(y[13] ? 1 : 0)} YL={(y[14] ? 1 : 0)} GL={(y[15] ? 1 : 0)}"
            : "Y=N/A";

        string line = $"[{DateTime.Now:HH:mm:ss.fff}] [步序 {prevCode} -> {snapshot.SfcStepCode}] k={snapshot.DirectionPulseK} | Origin={(snapshot.IsAtOrigin ? 1 : 0)} | {xSummary} | {ySummary} | {snapshot.StatusMessage}";
        _txtActionLog.AppendText(line + Environment.NewLine);
        _txtActionLog.SelectionStart = _txtActionLog.TextLength;
        _txtActionLog.ScrollToCaret();
    }

    /// <summary>
    /// 向量繪製官方 SFC 動作流程圖並支援目前步序反白顯示。
    /// </summary>
    private sealed class SfcDiagramCanvas : Panel
    {
        private MachineState? _activeState;
        private int _currentK;
        private int _completedCycles;

        private readonly Font _titleFont = new("Microsoft JhengHei UI", 12F, FontStyle.Bold);
        private readonly Font _stepNumFont = new("Segoe UI", 10F, FontStyle.Bold);
        private readonly Font _textFont = new("Microsoft JhengHei UI", 9.2F, FontStyle.Regular);
        private readonly Font _textBoldFont = new("Microsoft JhengHei UI", 9.2F, FontStyle.Bold);
        private readonly Font _condFont = new("Microsoft JhengHei UI", 8.6F, FontStyle.Regular);

        public SfcDiagramCanvas()
        {
            DoubleBuffered = true;
            BackColor = Color.White;
        }

        public void SetActiveState(MachineState? state, int k, int completedCycles)
        {
            if (_activeState != state || _currentK != k || _completedCycles != completedCycles)
            {
                _activeState = state;
                _currentK = k;
                _completedCycles = completedCycles;
                Invalidate();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _titleFont.Dispose();
                _stepNumFont.Dispose();
                _textFont.Dispose();
                _textBoldFont.Dispose();
                _condFont.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            using var linePen = new Pen(Color.FromArgb(51, 65, 85), 1.8f);
            using var boxPen = new Pen(Color.FromArgb(30, 41, 59), 1.5f);

            // ===== 左側標題：工作模式動作流程 =====
            DrawSectionTitle(g, new Rectangle(40, 12, 340, 32), "工作模式動作流程 (步序 1 ~ 13)");

            int lx = 44; // 主幹垂直線 X

            // 步序 1 (雙框初始步序)
            DrawSfcStep(g, lx, 56, "1", "N", "系統初始／待機燈亮 (GL)／運轉燈滅 (RL)", 345, 42,
                isInitial: true, isActive: _activeState == MachineState.Step01_Standby);
            DrawTransition(g, lx, 98, 152, "工作模式：COS1 右切  |  原點條件 & ST/RST");

            // 步序 2
            DrawSfcStep(g, lx, 152, "2", "S", $"推出工件 A (Y0)／運轉燈亮／s1 驅動計數器 k={_currentK}", 345, 42,
                isActive: _activeState == MachineState.Step02_PushAndCountK);
            DrawTransition(g, lx, 194, 224, "a1 (X0 推料前端點)");

            // 步序 3
            DrawSfcStep(g, lx, 224, "3", "S", "料件方向判別 (k=2 凹槽在左 / k=1 凹槽在右)", 345, 36,
                isActive: _activeState == MachineState.Step03_JudgeDirection);

            // 步序 3 分支到 4 與 4'
            int branchY = 276;
            int rightBranchX = 275;
            g.DrawLine(linePen, lx, 260, lx, 304);
            g.DrawLine(linePen, lx, branchY, rightBranchX, branchY);
            g.DrawLine(linePen, rightBranchX, branchY, rightBranchX, 304);
            DrawCondTick(g, lx, 290, "k=2 (凹槽在左)");
            DrawCondTick(g, rightBranchX, 290, "k=1 (凹槽在右)");

            // 步序 4 與 4'
            DrawSfcStep(g, lx, 304, "4", "S", "迴轉缸轉至 -90°\n(Y4 ON)", 165, 44,
                isActive: _activeState == MachineState.Step04_RotateMinus90);
            DrawSfcStep(g, rightBranchX, 304, "4'", "S", "迴轉缸轉至 +90°\n(Y3 ON)", 165, 44,
                isActive: _activeState == MachineState.Step04Prime_RotatePlus90);

            // 4 與 4' 匯合到步序 5
            int mergeY = 374;
            g.DrawLine(linePen, lx, 348, lx, 386);
            g.DrawLine(linePen, rightBranchX, 348, rightBranchX, mergeY);
            g.DrawLine(linePen, lx, mergeY, rightBranchX, mergeY);
            DrawCondTick(g, lx, 362, "b2 (X4)");
            DrawCondTick(g, rightBranchX, 362, "b1 (X3)");

            // 步序 5
            DrawSfcStep(g, lx, 386, "5", "S", "升降模組馬達旋轉 R1 下降 (Y7 ON)", 345, 36,
                isActive: _activeState == MachineState.Step05_LiftDownToPick);
            DrawTransition(g, lx, 422, 448, "d1 (X7 升降下端點)");

            // 調機暫停點 #1
            DrawTuningPauseBox(g, lx, 448, 345, 44,
                "COS2 中立(單一) / 右切(連續) 直接執行",
                "# COS2 左切(調機功能) & ST",
                isActive: _activeState == MachineState.Step05_TuningPause);
            g.DrawLine(linePen, lx, 492, lx, 510);

            // 步序 6
            DrawSfcStep(g, lx, 510, "6", "S", "真空吸盤吸 C+ (Y5 ON)", 345, 36,
                isActive: _activeState == MachineState.Step06_VacuumSuction);
            DrawTransition(g, lx, 546, 572, "ps1 (X5 真空壓力開關)");

            // 步序 7
            DrawSfcStep(g, lx, 572, "7", "S", "推料缸後退 (Y0 OFF)", 345, 36,
                isActive: _activeState == MachineState.Step07_PusherRetract);
            DrawTransition(g, lx, 608, 634, "a0 (X1 推料後端點)");

            // 步序 8
            DrawSfcStep(g, lx, 634, "8", "S", "升降模組馬達旋轉 R1 上升 (Y7 ON)", 345, 36,
                isActive: _activeState == MachineState.Step08_LiftUpWithPart);
            DrawTransition(g, lx, 670, 696, "d0 (X6 升降上端點)");

            // 步序 9
            DrawSfcStep(g, lx, 696, "9", "S", "迴轉缸轉至 0° 排料位 (Y3+Y4 同啟)", 345, 36,
                isActive: _activeState == MachineState.Step09_RotateToZero);
            DrawTransition(g, lx, 732, 758, "b0 (X2 迴轉 0° 端點)");

            // 步序 10
            DrawSfcStep(g, lx, 758, "10", "S", "升降模組馬達旋轉 R1 下降排料 (Y7 ON)", 345, 36,
                isActive: _activeState == MachineState.Step10_LiftDownToDrop);
            DrawTransition(g, lx, 794, 820, "d1 (X7 升降下端點)");

            // 調機暫停點 #2
            DrawTuningPauseBox(g, lx, 820, 345, 44,
                "COS2 中立(單一) / 右切(連續) 直接執行",
                "# COS2 左切(調機功能) & ST",
                isActive: _activeState == MachineState.Step10_TuningPause);
            g.DrawLine(linePen, lx, 864, lx, 882);

            // 步序 11
            DrawSfcStep(g, lx, 882, "11", "S", "吸盤放 C- (Y6 ON)", 345, 36,
                isActive: _activeState == MachineState.Step11_VacuumRelease);
            DrawTransition(g, lx, 918, 944, "/PS1 (X5=OFF)  →  續接右側 % (步序 12)");

            // ===== 右側上半：急停及復歸流程 (22 ~ 25) =====
            int rx = 560;
            DrawSectionTitle(g, new Rectangle(556, 12, 370, 32), "急停及復歸流程 (步序 22 ~ 25)");

            // (任何狀態) 橢圓
            var ovalRect = new Rectangle(rx - 44, 56, 98, 28);
            g.DrawEllipse(boxPen, ovalRect);
            DrawCenteredText(g, "任何狀態", _condFont, Color.FromArgb(30, 41, 59), ovalRect);
            DrawTransition(g, rx, 84, 118, "/EMS 按下急停鈕 (X17=OFF)");

            // 步序 22
            DrawSfcStep(g, rx, 118, "22", "E", "緊急停止／推料缸後退／燈號全滅", 325, 42,
                isActive: _activeState == MachineState.Step22_EmergencyStop, isEmergency: true);
            DrawTransition(g, rx, 160, 224, "EMS 解除  |  自動復歸：COS1 左切  |  ST/RST");

            // 步序 23
            DrawSfcStep(g, rx, 224, "23", "R", "升降馬達 R1 上升 (Y7)／黃燈 0.5s 閃爍 3~秒 T1", 325, 44,
                isActive: _activeState == MachineState.Step23_HomingLiftUp);
            DrawTransition(g, rx, 268, 298, "d0 (X6 升降上端點)");

            // 步序 24
            DrawSfcStep(g, rx, 298, "24", "R", "吸盤放 C- (Y6)／等待回原點與 T1", 325, 38,
                isActive: _activeState == MachineState.Step24_HomingReleaseAndWaitT1);
            DrawTransition(g, rx, 336, 368, "/PS1 (X5=OFF) & T1 (滿 3 秒)");

            // 步序 25
            DrawSfcStep(g, rx, 368, "25", "N", "機械停止(回機械原點)／待機燈亮／黃燈 YL 滅", 325, 42,
                isActive: _activeState == MachineState.Step25_HomingComplete);
            DrawTransition(g, rx, 410, 440, "↓ 回到步序 1 (待機狀態)");

            // 註記框：有 "#" 記號者，為調機暫停點
            var noteRect = new Rectangle(556, 480, 320, 34);
            using (var noteBrush = new SolidBrush(Color.FromArgb(254, 243, 199)))
            using (var notePen = new Pen(Color.FromArgb(217, 119, 6), 1.5f))
            {
                g.FillRectangle(noteBrush, noteRect);
                g.DrawRectangle(notePen, noteRect);
            }
            DrawCenteredText(g, "※ 有 \"#\" 記號者，為調機暫停點（按 ST/RST 繼續）", _textBoldFont, Color.FromArgb(146, 64, 14), noteRect);

            // ===== 右側下半：工作模式續接 % (步序 12 ~ 13) =====
            DrawSectionTitle(g, new Rectangle(556, 540, 370, 32), "工作模式續接 % (步序 12 ~ 13)");
            g.DrawString("% (承接步序 11 /PS1)", _textBoldFont, Brushes.DimGray, rx - 14, 582);
            g.DrawLine(linePen, rx, 602, rx, 622);

            // 步序 12
            DrawSfcStep(g, rx, 622, "12", "S", "升降模組馬達旋轉 R1 上升回上位 (Y7 ON)", 325, 40,
                isActive: _activeState == MachineState.Step12_LiftUpAfterDrop);
            DrawTransition(g, rx, 662, 694, "d0 (X6 升降上端點)");

            // 步序 13
            DrawSfcStep(g, rx, 694, "13", "S", $"模式判別、清除記憶（已完成 {_completedCycles} 件）", 325, 40,
                isActive: _activeState == MachineState.Step13_ModeJudgeAndClear);

            // 步序 13 三分支說明
            g.DrawLine(linePen, rx, 734, rx, 770);
            g.DrawLine(linePen, rx, 756, rx + 260, 756);
            g.DrawLine(linePen, rx + 130, 756, rx + 130, 790);
            g.DrawLine(linePen, rx + 260, 756, rx + 260, 790);

            g.DrawString("單一/調機\n  ↓ 回 1", _condFont, Brushes.Black, rx - 24, 776);
            g.DrawString("連續未滿 4 件\n  ↓ 回 2", _condFont, Brushes.Black, rx + 96, 794);
            g.DrawString("連續滿 4 件\n  ↓ 回 1", _condFont, Brushes.Black, rx + 226, 794);
        }

        private void DrawSectionTitle(Graphics g, Rectangle rect, string title)
        {
            using var bg = new SolidBrush(Color.FromArgb(241, 245, 249));
            using var border = new Pen(Color.FromArgb(71, 85, 105), 1.5f);
            g.FillRectangle(bg, rect);
            g.DrawRectangle(border, rect);
            DrawCenteredText(g, title, _titleFont, Color.FromArgb(15, 23, 42), rect);
        }

        private void DrawSfcStep(
            Graphics g,
            int centerX,
            int y,
            string stepNum,
            string actionType,
            string actionDesc,
            int descWidth,
            int height,
            bool isInitial = false,
            bool isActive = false,
            bool isEmergency = false)
        {
            var numRect = new Rectangle(centerX - 18, y, 36, height);
            var typeRect = new Rectangle(numRect.Right + 10, y, 28, height);
            var descRect = new Rectangle(typeRect.Right, y, descWidth, height);

            // 決定反白配色
            Color fillBg;
            Color textColor;
            Color borderColor;

            if (isActive)
            {
                if (isEmergency)
                {
                    fillBg = Color.FromArgb(220, 38, 38);
                    borderColor = Color.FromArgb(153, 27, 27);
                }
                else if (stepNum is "1" or "25")
                {
                    fillBg = Color.FromArgb(22, 163, 74);
                    borderColor = Color.FromArgb(21, 128, 61);
                }
                else
                {
                    fillBg = Color.FromArgb(37, 99, 235);
                    borderColor = Color.FromArgb(30, 64, 175);
                }
                textColor = Color.White;
            }
            else
            {
                fillBg = Color.White;
                textColor = Color.FromArgb(30, 41, 59);
                borderColor = Color.FromArgb(51, 65, 85);
            }

            // 若為目前執行步序，外圍加上明顯反白光框
            if (isActive)
            {
                var glowRect = new Rectangle(numRect.Left - 4, y - 4, descRect.Right - numRect.Left + 8, height + 8);
                using var glowBrush = new SolidBrush(Color.FromArgb(45, fillBg));
                g.FillRectangle(glowBrush, glowRect);
            }

            using var bgBrush = new SolidBrush(fillBg);
            using var pen = new Pen(borderColor, isActive ? 2.4f : 1.4f);

            // 編號框
            g.FillRectangle(bgBrush, numRect);
            g.DrawRectangle(pen, numRect);
            if (isInitial)
            {
                g.DrawRectangle(pen, Rectangle.Inflate(numRect, -3, -3));
            }
            DrawCenteredText(g, stepNum, _stepNumFont, textColor, numRect);

            // 連接短線
            g.DrawLine(pen, numRect.Right, y + height / 2, typeRect.Left, y + height / 2);

            // 動作類型框 (N / S / R / E)
            g.FillRectangle(bgBrush, typeRect);
            g.DrawRectangle(pen, typeRect);
            DrawCenteredText(g, actionType, _stepNumFont, textColor, typeRect);

            // 動作說明框
            g.FillRectangle(bgBrush, descRect);
            g.DrawRectangle(pen, descRect);

            var paddedDesc = Rectangle.Inflate(descRect, -6, -2);
            TextRenderer.DrawText(
                g,
                isActive ? $"▶ {actionDesc}" : actionDesc,
                isActive ? _textBoldFont : _textFont,
                paddedDesc,
                textColor,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        }

        private void DrawTuningPauseBox(
            Graphics g,
            int centerX,
            int y,
            int descWidth,
            int height,
            string normalText,
            string tuningText,
            bool isActive)
        {
            using var linePen = new Pen(Color.FromArgb(51, 65, 85), 1.8f);
            g.DrawLine(linePen, centerX, y, centerX, y + height);

            var boxRect = new Rectangle(centerX + 28, y, descWidth + 28, height);
            Color bg = isActive ? Color.FromArgb(217, 119, 6) : Color.FromArgb(255, 251, 235);
            Color fg = isActive ? Color.White : Color.FromArgb(146, 64, 14);
            Color border = isActive ? Color.FromArgb(146, 64, 14) : Color.FromArgb(217, 119, 6);

            using var bgBrush = new SolidBrush(bg);
            using var borderPen = new Pen(border, isActive ? 2.4f : 1.3f);
            g.FillRectangle(bgBrush, boxRect);
            g.DrawRectangle(borderPen, boxRect);

            string text = isActive
                ? $"⏸ 【調機暫停中】{tuningText}"
                : $"{normalText}\n{tuningText}";
            TextRenderer.DrawText(
                g,
                text,
                isActive ? _textBoldFont : _condFont,
                Rectangle.Inflate(boxRect, -6, -2),
                fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }

        private void DrawTransition(Graphics g, int x, int y1, int y2, string label)
        {
            using var pen = new Pen(Color.FromArgb(51, 65, 85), 1.8f);
            g.DrawLine(pen, x, y1, x, y2);
            int midY = (y1 + y2) / 2;
            DrawCondTick(g, x, midY, label);
        }

        private void DrawCondTick(Graphics g, int x, int y, string label)
        {
            using var pen = new Pen(Color.FromArgb(30, 41, 59), 2.2f);
            g.DrawLine(pen, x - 9, y, x + 9, y);
            using var brush = new SolidBrush(Color.FromArgb(51, 65, 85));
            g.DrawString(label, _condFont, brush, x + 13, y - 8);
        }

        private static void DrawCenteredText(Graphics g, string text, Font font, Color color, Rectangle rect)
        {
            TextRenderer.DrawText(
                g,
                text,
                font,
                rect,
                color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }
}
