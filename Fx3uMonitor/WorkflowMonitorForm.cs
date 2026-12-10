using Fx3uMonitor.Automation;

namespace Fx3uMonitor;

/// <summary>
/// 獨立的動作流程監控視窗：同時條列「復歸、單一、連續、指定(調機)」全部步驟，
/// 並於程式執行時以高亮底色與箭頭明確標示目前所在模式與步驟。
/// </summary>
public sealed class WorkflowMonitorForm : Form
{
    private readonly Panel _pnlBanner;
    private readonly Label _lblBannerMode;
    private readonly Label _lblBannerStep;
    private readonly Label _lblBannerDetail;

    private readonly GroupBox _grpHoming;
    private readonly GroupBox _grpSingle;
    private readonly GroupBox _grpContinuous;
    private readonly GroupBox _grpTuning;

    private readonly ListView _lvHoming;
    private readonly ListView _lvSingle;
    private readonly ListView _lvContinuous;
    private readonly ListView _lvTuning;
    private readonly TextBox _txtActionLog;
    private readonly Button _btnCopyLog;
    private readonly Button _btnClearLog;
    private readonly Font _boldListFont = new("Microsoft JhengHei UI", 9F, FontStyle.Bold);

    private MachineState? _lastLoggedState;
    private string? _lastLoggedMessage;

    private static readonly (string Code, string Title, string Condition)[] HomingSteps =
    [
        ("H0", "準備復歸", "解除急停、COS1=復歸(OFF)、按下 ST/RST"),
        ("H1", "步驟 1/4：升降升至上位", "Y7 ON → 等待 X6 (d0) = ON → Y7 OFF"),
        ("H2", "步驟 2/4：推料退回後位", "Y0 OFF → 等待 X1 (a0) = ON"),
        ("H3", "步驟 3/4：有料時轉至 0°", "若 X5(ps1)=ON → Y3+Y4 同啟 → 等 X2(b0)=ON"),
        ("H4", "步驟 3/4：有料時放氣排料", "Y6 ON → 等 X5(ps1)=OFF + 0.5 秒滑落"),
        ("H5", "步驟 4/4：黃燈閃爍滿 3 秒", "確認原點成立，YL(Y16) 0.5s 閃爍 >= 3 秒"),
        ("H6", "復歸完成 → 待機狀態", "YL 滅、GL(Y17) 綠燈亮，可啟動工作模式")
    ];

    private static readonly (string Code, string Title, string Condition)[] SingleSteps =
    [
        ("S0", "待機原點就緒", "a0=ON, d0=ON, ps1=OFF, GL亮 → 按 ST/RST"),
        ("S1", "推料缸伸出", "Y0 ON → 等待 X0 (a1) = ON"),
        ("S2", "方向判別與迴轉定位", "X10 1次→朝左+90°(Y3/X3)；2次→朝右-90°(Y4/X4)"),
        ("S3", "升降模組下降", "Y7 ON → 等待 X7 (d1) = ON → Y7 OFF"),
        ("S4", "真空吸盤吸料", "Y5 ON → 等待 X5 (ps1) = ON → Y5 OFF"),
        ("S5", "升降上升與推料退回", "Y7→X6(d0)=ON 且 Y0 OFF→X1(a0)=ON"),
        ("S6", "迴轉至 0° 排料位", "Y3+Y4 同啟 → 等待 X2 (b0) = ON"),
        ("S7", "上位放氣排料", "Y6 ON → 等 X5(ps1)=OFF + 0.5s 滑落"),
        ("S8", "單一循環完成", "回到待機狀態 (GL 亮、RL 滅)")
    ];

    private static readonly (string Code, string Title, string Condition)[] ContinuousSteps =
    [
        ("C0", "待機原點就緒", "COS2=連續循環 → 按 ST/RST (運轉中切換無效)"),
        ("C1", "S1 推料缸伸出", "Y0 ON → 等待 X0 (a1) = ON"),
        ("C2", "S2 方向判別與迴轉定位", "X10 1次→朝左+90°(Y3/X3)；2次→朝右-90°(Y4/X4)"),
        ("C3", "S3 升降模組下降", "Y7 ON → 等待 X7 (d1) = ON → Y7 OFF"),
        ("C4", "S4 真空吸盤吸料", "Y5 ON → 等待 X5 (ps1) = ON → Y5 OFF"),
        ("C5", "S5 升降上升與推料退回", "Y7→X6(d0)=ON 且 Y0 OFF→X1(a0)=ON"),
        ("C6", "S6 迴轉至 0° 排料位", "Y3+Y4 同啟 → 等待 X2 (b0) = ON"),
        ("C7", "S7 上位放氣排料", "Y6 ON → 等 X5(ps1)=OFF + 0.5s，件數 +1"),
        ("C8", "件數檢查 (目標 4 件)", "未滿 4 件自動回 C1；滿 4 件回待機 (GL 亮)")
    ];

    private static readonly (string Code, string Title, string Condition)[] TuningSteps =
    [
        ("T0", "待機原點就緒", "COS2=指定功能 → 按 ST/RST 進入調機"),
        ("T1", "S1 推料缸伸出 (#)", "Y0 ON → X0(a1)=ON → # 暫停等 ST/RST"),
        ("T2", "S2 方向判別與迴轉 (#)", "+90° / -90° 到位 → # 暫停等 ST/RST"),
        ("T3", "S3 升降模組下降 (#)", "Y7 ON → X7(d1)=ON → # 暫停等 ST/RST"),
        ("T4", "S4 真空吸盤吸料 (#)", "Y5 ON → X5(ps1)=ON → # 暫停等 ST/RST"),
        ("T5", "S5 升降上升與推料退回 (#)", "X6(d0) 且 X1(a0)=ON → # 暫停等 ST/RST"),
        ("T6", "S6 迴轉至 0° 排料位 (#)", "Y3+Y4 → X2(b0)=ON → # 暫停等 ST/RST"),
        ("T7", "S7 上位放氣排料 (#)", "Y6 ON → X5(ps1)=OFF + 0.5s 滑落"),
        ("T8", "調機流程完成", "回到待機狀態 (GL 亮、RL 滅)")
    ];

    public WorkflowMonitorForm()
    {
        Text = "機丙第三題 — 動作流程步驟監控視窗 (復歸 / 單一 / 連續 / 指定)";
        Size = new Size(1220, 780);
        MinimumSize = new Size(980, 660);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(241, 245, 249);
        Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Regular);

        // ===== 頂部即時狀態橫幅 =====
        _pnlBanner = new Panel
        {
            Dock = DockStyle.Top,
            Height = 92,
            BackColor = Color.FromArgb(30, 41, 59),
            Padding = new Padding(16, 10, 16, 10)
        };

        _lblBannerMode = new Label
        {
            Text = "目前執行模式：尚未啟動自動控制",
            Location = new Point(16, 10),
            AutoSize = true,
            ForeColor = Color.FromArgb(148, 163, 184),
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold)
        };

        _lblBannerStep = new Label
        {
            Text = "▶ 目前步驟：等待主視窗啟動自動控制",
            Location = new Point(16, 32),
            Size = new Size(1160, 28),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            ForeColor = Color.White,
            Font = new Font("Microsoft JhengHei UI", 12F, FontStyle.Bold)
        };

        _lblBannerDetail = new Label
        {
            Text = "提示：執行復歸、單一循環、連續循環或指定(調機)時，下方對應區塊將自動高亮目前步驟。",
            Location = new Point(16, 62),
            Size = new Size(1160, 22),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            ForeColor = Color.FromArgb(226, 232, 240),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };

        _pnlBanner.Controls.AddRange([_lblBannerMode, _lblBannerStep, _lblBannerDetail]);

        // ===== 2x2 四象限流程表 =====
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            Padding = new Padding(10),
            BackColor = Color.FromArgb(241, 245, 249)
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));

        (_grpHoming, _lvHoming) = CreateWorkflowGroup("1. 復歸模式 (Homing — COS1 左切)", HomingSteps);
        (_grpSingle, _lvSingle) = CreateWorkflowGroup("2. 單一循環 (Single Cycle — COS2 中段)", SingleSteps);
        (_grpContinuous, _lvContinuous) = CreateWorkflowGroup("3. 連續循環 (Continuous — COS2 右切，目標 4 件)", ContinuousSteps);
        (_grpTuning, _lvTuning) = CreateWorkflowGroup("4. 指定功能 / 調機模式 (Step Tuning # — COS2 左切)", TuningSteps);

        grid.Controls.Add(_grpHoming, 0, 0);
        grid.Controls.Add(_grpSingle, 1, 0);
        grid.Controls.Add(_grpContinuous, 0, 1);
        grid.Controls.Add(_grpTuning, 1, 1);

        // ===== 底部動作流程 Log 區（支援一鍵複製） =====
        var grpActionLog = new GroupBox
        {
            Text = "動作流程 Log（自動記錄步驟切換與當下 X/Y 感測器數值，可反白或一鍵複製）",
            Dock = DockStyle.Bottom,
            Height = 165,
            Padding = new Padding(10, 4, 10, 8),
            BackColor = Color.White,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };

        var logToolbar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 30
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
            Font = new Font("Consolas", 9F, FontStyle.Regular)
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

        Controls.Add(grid);
        Controls.Add(grpActionLog);
        Controls.Add(_pnlBanner);
    }

    private static (GroupBox Group, ListView List) CreateWorkflowGroup(
        string title,
        (string Code, string Title, string Condition)[] steps)
    {
        var grp = new GroupBox
        {
            Text = title,
            Dock = DockStyle.Fill,
            Margin = new Padding(6),
            Padding = new Padding(8),
            BackColor = Color.White,
            Font = new Font("Microsoft JhengHei UI", 10F, FontStyle.Bold),
            ForeColor = Color.FromArgb(30, 41, 59)
        };

        var lv = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            HeaderStyle = ColumnHeaderStyle.Nonclickable,
            HideSelection = true,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };

        lv.Columns.Add("狀態", 54);
        lv.Columns.Add("步驟", 175);
        lv.Columns.Add("動作與轉移條件", 320);

        foreach (var (code, stepTitle, condition) in steps)
        {
            var item = new ListViewItem(code);
            item.SubItems.Add(stepTitle);
            item.SubItems.Add(condition);
            lv.Items.Add(item);
        }

        grp.Controls.Add(lv);
        return (grp, lv);
    }

    /// <summary>
    /// 依據自動控制狀態快照即時更新目前模式、橫幅、四格步驟高亮與動作 Log。
    /// </summary>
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

        ResetAllHighlights();

        if (!autoEnabled || snapshot is null)
        {
            _lastLoggedState = null;
            _lastLoggedMessage = null;
            _pnlBanner.BackColor = Color.FromArgb(51, 65, 85);
            _lblBannerMode.Text = "目前執行模式：尚未啟動自動控制";
            _lblBannerStep.Text = "▶ 目前步驟：請於主視窗啟動「機丙第三題自動控制」";
            _lblBannerDetail.Text = "啟動後將即時顯示復歸、單一、連續或指定(調機)的執行位置。";
            return;
        }

        // 判斷目前屬於哪一個流程面板與步驟索引
        (string modeLabel, GroupBox? activeGroup, ListView? activeList, int activeIndex, bool isPaused) =
            ResolveActiveLocation(currentPanel, snapshot);

        // 狀態改變或重要原因變化時寫入動作 Log
        AppendActionLogIfChanged(snapshot, currentPanel, currentX, currentY);

        // 更新橫幅樣式
        if (snapshot.State == MachineState.EmergencyStop)
        {
            _pnlBanner.BackColor = Color.FromArgb(185, 28, 28);
            _lblBannerMode.Text = "⚠ 緊急停止狀態 (EMS)";
            _lblBannerStep.Text = $"▶ 目前步驟：{snapshot.StateDisplayName}";
        }
        else if (isPaused)
        {
            _pnlBanner.BackColor = Color.FromArgb(180, 83, 9);
            _lblBannerMode.Text = $"目前執行模式：{modeLabel}（調機 # 暫停等待中）";
            _lblBannerStep.Text = $"⏸ 目前步驟：{snapshot.StateDisplayName}";
        }
        else if (snapshot.State == MachineState.Standby)
        {
            _pnlBanner.BackColor = Color.FromArgb(21, 128, 61);
            _lblBannerMode.Text = $"目前執行模式：{modeLabel}";
            _lblBannerStep.Text = $"✔ 目前步驟：{snapshot.StateDisplayName}（完成件數：{snapshot.CompletedCycles}/{snapshot.TargetCycles}）";
        }
        else
        {
            _pnlBanner.BackColor = Color.FromArgb(29, 78, 216);
            _lblBannerMode.Text = $"目前執行模式：{modeLabel}（完成件數：{snapshot.CompletedCycles}/{snapshot.TargetCycles}）";
            _lblBannerStep.Text = $"▶ 目前步驟：{snapshot.StateDisplayName}";
        }

        _lblBannerDetail.Text = snapshot.StatusMessage;

        // 更新連續循環群組標題中的件數
        _grpContinuous.Text = $"3. 連續循環 (Continuous — COS2 右切，進度 {snapshot.CompletedCycles}/4 件)";

        if (activeGroup is not null && activeList is not null)
        {
            activeGroup.BackColor = Color.FromArgb(239, 246, 255);
            activeGroup.ForeColor = Color.FromArgb(29, 78, 216);

            HighlightStepList(activeList, activeIndex, isPaused, snapshot.State == MachineState.Standby);
        }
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
            && !snapshot.StatusMessage.Contains("倒數", StringComparison.Ordinal);

        if (!stateChanged && !importantMsgChanged)
        {
            return;
        }

        string prevName = _lastLoggedState?.ToString() ?? "START";
        _lastLoggedState = snapshot.State;
        _lastLoggedMessage = snapshot.StatusMessage;

        string xSummary = x is { Length: >= 16 }
            ? $"X0={(x[0] ? 1 : 0)} X1={(x[1] ? 1 : 0)} X2={(x[2] ? 1 : 0)} X3={(x[3] ? 1 : 0)} X4={(x[4] ? 1 : 0)} X5={(x[5] ? 1 : 0)} X6={(x[6] ? 1 : 0)} X7={(x[7] ? 1 : 0)} X10={(x[8] ? 1 : 0)} | X13={(x[11] ? 1 : 0)} X16={(x[14] ? 1 : 0)} X17={(x[15] ? 1 : 0)}"
            : "X=N/A";

        string ySummary = y is { Length: >= 16 }
            ? $"Y0={(y[0] ? 1 : 0)} Y3={(y[3] ? 1 : 0)} Y4={(y[4] ? 1 : 0)} Y5={(y[5] ? 1 : 0)} Y6={(y[6] ? 1 : 0)} Y7={(y[7] ? 1 : 0)} RL={(y[13] ? 1 : 0)} YL={(y[14] ? 1 : 0)} GL={(y[15] ? 1 : 0)}"
            : "Y=N/A";

        string line = $"[{DateTime.Now:HH:mm:ss.fff}] [{prevName} -> {snapshot.State}] Panel({panel.MainMode}/{panel.WorkSubMode}, ST={(panel.StartResetPressed ? 1 : 0)}, EMS={(panel.EmsTriggered ? 1 : 0)}) | Origin={(snapshot.IsAtOrigin ? 1 : 0)} | {xSummary} | {ySummary} | {snapshot.StatusMessage}";
        _txtActionLog.AppendText(line + Environment.NewLine);
        _txtActionLog.SelectionStart = _txtActionLog.TextLength;
        _txtActionLog.ScrollToCaret();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _boldListFont.Dispose();
        }
        base.Dispose(disposing);
    }

    private (string ModeLabel, GroupBox? Group, ListView? List, int StepIndex, bool IsPaused) ResolveActiveLocation(
        PanelInputs panel,
        Mech03Snapshot snapshot)
    {
        switch (snapshot.State)
        {
            case MachineState.EmergencyStop:
                return ("緊急停止 (EMS)", null, null, -1, false);

            case MachineState.Uninitialized:
                return ("復歸模式 (尚未完成復歸)", _grpHoming, _lvHoming, 0, false);

            case MachineState.Homing_LiftUp:
                return ("復歸模式 (Homing)", _grpHoming, _lvHoming, 1, false);

            case MachineState.Homing_RetractPusher:
                return ("復歸模式 (Homing)", _grpHoming, _lvHoming, 2, false);

            case MachineState.Homing_RotateToZero:
                return ("復歸模式 (Homing)", _grpHoming, _lvHoming, 3, false);

            case MachineState.Homing_ReleasePart:
                return ("復歸模式 (Homing)", _grpHoming, _lvHoming, 4, false);

            case MachineState.Homing_WaitMinDuration:
                return ("復歸模式 (Homing)", _grpHoming, _lvHoming, 5, false);

            case MachineState.Standby:
                if (panel.MainMode == MainMode.Homing)
                {
                    return ("復歸完成 → 待機狀態", _grpHoming, _lvHoming, 6, false);
                }
                return panel.WorkSubMode switch
                {
                    WorkSubMode.ContinuousCycle => ("連續循環 — 待機就緒", _grpContinuous, _lvContinuous, 0, false),
                    WorkSubMode.StepTuning => ("指定功能 (調機) — 待機就緒", _grpTuning, _lvTuning, 0, false),
                    _ => ("單一循環 — 待機就緒", _grpSingle, _lvSingle, 0, false)
                };

            case MachineState.Work_WaitNextStep:
                int pausedIndex = MapWorkStateToIndex(snapshot.NextStepAfterPause ?? MachineState.Work_S1_PushOut) - 1;
                pausedIndex = Math.Clamp(pausedIndex, 1, 7);
                return ("指定功能 / 調機模式 (# 暫停)", _grpTuning, _lvTuning, pausedIndex, true);

            default:
                int workIdx = MapWorkStateToIndex(snapshot.State);
                return snapshot.ActiveWorkSubMode switch
                {
                    WorkSubMode.ContinuousCycle => ("連續循環 (Continuous)", _grpContinuous, _lvContinuous, workIdx, false),
                    WorkSubMode.StepTuning => ("指定功能 / 調機模式 (#)", _grpTuning, _lvTuning, workIdx, false),
                    _ => ("單一循環 (Single Cycle)", _grpSingle, _lvSingle, workIdx, false)
                };
        }
    }

    private static int MapWorkStateToIndex(MachineState state) => state switch
    {
        MachineState.Work_S1_PushOut => 1,
        MachineState.Work_S2_RotateToPick => 2,
        MachineState.Work_S3_LiftDown => 3,
        MachineState.Work_S4_VacuumPick => 4,
        MachineState.Work_S5_LiftUpAndRetract => 5,
        MachineState.Work_S6_RotateToZero => 6,
        MachineState.Work_S7_ReleasePart => 7,
        _ => 0
    };

    private void ResetAllHighlights()
    {
        ResetGroup(_grpHoming, _lvHoming, HomingSteps);
        ResetGroup(_grpSingle, _lvSingle, SingleSteps);
        ResetGroup(_grpContinuous, _lvContinuous, ContinuousSteps);
        ResetGroup(_grpTuning, _lvTuning, TuningSteps);
    }

    private static void ResetGroup(GroupBox grp, ListView lv, (string Code, string Title, string Condition)[] steps)
    {
        grp.BackColor = Color.White;
        grp.ForeColor = Color.FromArgb(30, 41, 59);

        for (int i = 0; i < lv.Items.Count; i++)
        {
            var item = lv.Items[i];
            item.Text = steps[i].Code;
            item.BackColor = Color.White;
            item.ForeColor = Color.FromArgb(51, 65, 85);
            item.Font = lv.Font;
        }
    }

    private void HighlightStepList(ListView lv, int activeIndex, bool isPaused, bool isStandby)
    {
        if (activeIndex < 0 || activeIndex >= lv.Items.Count)
        {
            return;
        }

        for (int i = 0; i < lv.Items.Count; i++)
        {
            var item = lv.Items[i];
            if (i < activeIndex)
            {
                item.Text = "✓ " + item.Text;
                item.BackColor = Color.FromArgb(240, 253, 244);
                item.ForeColor = Color.FromArgb(21, 128, 61);
            }
            else if (i == activeIndex)
            {
                if (isPaused)
                {
                    item.Text = "⏸ " + item.Text;
                    item.BackColor = Color.FromArgb(254, 243, 199);
                    item.ForeColor = Color.FromArgb(146, 64, 14);
                }
                else if (isStandby)
                {
                    item.Text = "✔ " + item.Text;
                    item.BackColor = Color.FromArgb(22, 163, 74);
                    item.ForeColor = Color.White;
                }
                else
                {
                    item.Text = "▶ " + item.Text;
                    item.BackColor = Color.FromArgb(37, 99, 235);
                    item.ForeColor = Color.White;
                }
                item.Font = _boldListFont;
                item.EnsureVisible();
            }
        }
    }
}
