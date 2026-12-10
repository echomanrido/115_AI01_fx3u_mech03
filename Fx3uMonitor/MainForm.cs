using Fx3uMonitor.Automation;
using Fx3uMonitor.Plc;

namespace Fx3uMonitor;

public partial class MainForm : Form
{
    private const int MaxLogLines = 300;

    private IFx3uPlcClient? _plcClient;
    private readonly bool[] _currentXStates = new bool[Fx3uProtocol.PointCount];
    private readonly bool[] _currentYStates = new bool[Fx3uProtocol.PointCount];
    private bool _isPollingBusy;

    // ===== Step 2 機丙第三題自動控制狀態 =====
    private readonly Mech03Controller _mech03Controller = new();
    private bool _autoControlEnabled;
    private bool _softStartResetPendingPulse;
    private MachineState? _lastLoggedAutoState;
    private WorkflowMonitorForm? _workflowForm;
    private Mech03Snapshot? _lastAutoSnapshot;
    private PanelInputs _lastPanelInputs;

    public MainForm()
    {
        InitializeComponent();
        RefreshAvailablePorts();
        UpdateConnectionUiState(false);
        UpdateSoftPanelEnabledState();
    }

    private void RefreshAvailablePorts()
    {
        string? previous = cboPorts.SelectedItem as string;
        cboPorts.Items.Clear();

        string[] ports = Fx3uSerialClient.GetAvailablePorts();
        foreach (string port in ports)
        {
            cboPorts.Items.Add(port);
        }

        if (cboPorts.Items.Count > 0)
        {
            int idx = previous is not null ? cboPorts.Items.IndexOf(previous) : -1;
            cboPorts.SelectedIndex = idx >= 0 ? idx : 0;
        }
    }

    private void ConnectionMode_CheckedChanged(object? sender, EventArgs e)
    {
        bool isSerial = rdoSerialMode.Checked;
        bool isConnected = _plcClient is { IsConnected: true };

        cboPorts.Enabled = isSerial && !isConnected;
        btnRefreshPorts.Enabled = isSerial && !isConnected;
        lblSimulatorHint.Visible = !isSerial;

        UpdateSimulatorLampCursors();
    }

    private void BtnRefreshPorts_Click(object? sender, EventArgs e)
    {
        RefreshAvailablePorts();
        AppendLog($"[系統] 已重新掃描序列埠，共偵測到 {cboPorts.Items.Count} 個 COM Port。");
    }

    private async void BtnConnect_Click(object? sender, EventArgs e)
    {
        if (_plcClient is { IsConnected: true })
        {
            DisconnectPlc();
            return;
        }

        try
        {
            IFx3uPlcClient client;
            string portName = string.Empty;

            if (rdoSerialMode.Checked)
            {
                if (cboPorts.SelectedItem is not string selectedPort || string.IsNullOrWhiteSpace(selectedPort))
                {
                    MessageBox.Show(
                        "目前未偵測到可用的 COM Port。\n請確認 FX3U 通訊線已連接，或切換至「模擬器模式」進行測試。",
                        "無法連線",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    return;
                }

                portName = selectedPort;
                client = new Fx3uSerialClient();
            }
            else
            {
                client = new Fx3uSimulatorClient();
            }

            client.RawLogEmitted += OnPlcRawLogEmitted;
            client.Connect(portName);

            _plcClient = client;
            UpdateConnectionUiState(true);

            // 連線成功後立即執行一次完整讀取，確保畫面狀態同步
            await PollOnceAsync();

            if (chkAutoPoll.Checked)
            {
                pollTimer.Start();
            }
        }
        catch (Exception ex)
        {
            AppendLog($"[錯誤] 連線失敗：{ex.Message}");
            MessageBox.Show($"連線失敗：\n{ex.Message}", "連線錯誤", MessageBoxButtons.OK, MessageBoxIcon.Error);
            DisconnectPlc();
        }
    }

    private void DisconnectPlc()
    {
        pollTimer.Stop();
        StopAutoControl(logReason: false);

        if (_plcClient is not null)
        {
            _plcClient.RawLogEmitted -= OnPlcRawLogEmitted;
            try
            {
                _plcClient.Disconnect();
            }
            catch
            {
                // 忽略斷線時的例外
            }
            finally
            {
                _plcClient.Dispose();
                _plcClient = null;
            }
        }

        Array.Clear(_currentXStates);
        Array.Clear(_currentYStates);
        ApplyXStatesToUi(_currentXStates);
        ApplyYStatesToUi(_currentYStates);
        UpdateConnectionUiState(false);
    }

    private void UpdateConnectionUiState(bool connected)
    {
        rdoSerialMode.Enabled = !connected;
        rdoSimulatorMode.Enabled = !connected;
        cboPorts.Enabled = !connected && rdoSerialMode.Checked;
        btnRefreshPorts.Enabled = !connected && rdoSerialMode.Checked;
        btnReadOnce.Enabled = connected;
        btnToggleAuto.Enabled = connected;

        btnConnect.Text = connected ? "斷線" : "連線";
        btnConnect.BackColor = connected
            ? Color.FromArgb(220, 38, 38)
            : Color.FromArgb(37, 99, 235);

        lblConnectionStatus.Text = connected && _plcClient is not null
            ? $"狀態：已連線 — {_plcClient.ConnectionInfo}"
            : "狀態：尚未連線";
        lblConnectionStatus.ForeColor = connected
            ? Color.FromArgb(21, 128, 61)
            : Color.FromArgb(100, 116, 139);

        UpdateManualYButtonsEnabled();
        UpdateSimulatorLampCursors();
        lblSimulatorHint.Visible = rdoSimulatorMode.Checked;
    }

    private void UpdateManualYButtonsEnabled()
    {
        bool allowManual = _plcClient is { IsConnected: true } && !_autoControlEnabled;
        foreach (var btn in _yButtons)
        {
            btn.Enabled = allowManual;
        }
    }

    private void UpdateSimulatorLampCursors()
    {
        bool canClickX = _plcClient is Fx3uSimulatorClient { IsConnected: true };
        foreach (var lamp in _xLamps)
        {
            lamp.Cursor = canClickX ? Cursors.Hand : Cursors.Default;
        }
        foreach (var lamp in _autoSensorLamps)
        {
            lamp.Cursor = canClickX ? Cursors.Hand : Cursors.Default;
        }
    }

    // ===== Step 2 自動控制按鈕與面板事件 =====

    private async void BtnToggleAuto_Click(object? sender, EventArgs e)
    {
        if (_autoControlEnabled)
        {
            StopAutoControl(logReason: true);
            return;
        }

        if (_plcClient is not { IsConnected: true })
        {
            return;
        }

        _mech03Controller.Reset();
        _softStartResetPendingPulse = false;
        _lastLoggedAutoState = null;
        _autoControlEnabled = true;

        btnToggleAuto.Text = "停止自動控制";
        btnToggleAuto.BackColor = Color.FromArgb(220, 38, 38);
        UpdateManualYButtonsEnabled();

        if (!chkAutoPoll.Checked)
        {
            chkAutoPoll.Checked = true;
        }
        pollTimer.Start();

        AppendLog("[自動控制] 已啟動機丙第三題狀態機控制。");
        await PollOnceAsync();
    }

    private void BtnOpenWorkflowWindow_Click(object? sender, EventArgs e)
    {
        if (_workflowForm is null || _workflowForm.IsDisposed)
        {
            _workflowForm = new WorkflowMonitorForm();
            _workflowForm.Show(this);
        }
        else
        {
            if (_workflowForm.WindowState == FormWindowState.Minimized)
            {
                _workflowForm.WindowState = FormWindowState.Normal;
            }
            _workflowForm.BringToFront();
            _workflowForm.Focus();
        }

        _workflowForm.UpdateProgress(_autoControlEnabled, _lastPanelInputs, _lastAutoSnapshot, (bool[])_currentXStates.Clone(), (bool[])_currentYStates.Clone());
    }

    private void UpdateWorkflowWindow()
    {
        if (_workflowForm is { IsDisposed: false })
        {
            _workflowForm.UpdateProgress(_autoControlEnabled, _lastPanelInputs, _lastAutoSnapshot, (bool[])_currentXStates.Clone(), (bool[])_currentYStates.Clone());
        }
    }

    private void StopAutoControl(bool logReason)
    {
        if (!_autoControlEnabled)
        {
            return;
        }

        _autoControlEnabled = false;
        _softStartResetPendingPulse = false;
        _lastLoggedAutoState = null;
        _lastAutoSnapshot = null;

        btnToggleAuto.Text = "啟動自動控制";
        btnToggleAuto.BackColor = Color.FromArgb(16, 185, 129);
        lblCurrentStateValue.Text = "已停止自動控制";
        lblStatusDetail.Text = "自動控制已停止，目前可切回「手動 I/O 監控」自由操作。";
        lstWorkflowSteps.ClearSelected();

        UpdateManualYButtonsEnabled();
        UpdateWorkflowWindow();

        if (logReason)
        {
            AppendLog("[自動控制] 已停止機丙第三題狀態機控制。");
        }
    }

    private void PanelSource_CheckedChanged(object? sender, EventArgs e)
    {
        UpdateSoftPanelEnabledState();
    }

    private void UpdateSoftPanelEnabledState()
    {
        bool useSoft = rdoSoftwarePanel.Checked;
        grpCos1.Enabled = useSoft;
        grpCos2.Enabled = useSoft;
        btnSoftStartReset.Enabled = useSoft;
        chkSoftEms.Enabled = useSoft;
    }

    private async void BtnSoftStartReset_Click(object? sender, EventArgs e)
    {
        if (!_autoControlEnabled)
        {
            MessageBox.Show("請先點擊「啟動自動控制」後再按 ST/RST。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _softStartResetPendingPulse = true;
        await PollOnceAsync();
    }

    private async void ChkSoftEms_CheckedChanged(object? sender, EventArgs e)
    {
        if (chkSoftEms.Checked)
        {
            chkSoftEms.Text = "EMS 緊急停止 (已觸發 — 點擊解除)";
            chkSoftEms.BackColor = Color.FromArgb(220, 38, 38);
            chkSoftEms.ForeColor = Color.White;
        }
        else
        {
            chkSoftEms.Text = "EMS 緊急停止 (目前：正常)";
            chkSoftEms.BackColor = Color.FromArgb(254, 226, 226);
            chkSoftEms.ForeColor = Color.FromArgb(185, 28, 28);
        }

        if (_autoControlEnabled)
        {
            await PollOnceAsync();
        }
    }

    private PanelInputs ReadCurrentPanelInputs()
    {
        if (rdoHardwarePanel.Checked)
        {
            return PanelInputs.FromPlcInputs(_currentXStates);
        }

        MainMode mainMode = rdoCos1Work.Checked ? MainMode.Work : MainMode.Homing;
        WorkSubMode subMode = rdoCos2Continuous.Checked
            ? WorkSubMode.ContinuousCycle
            : rdoCos2Tuning.Checked
                ? WorkSubMode.StepTuning
                : WorkSubMode.SingleCycle;

        bool startPulse = _softStartResetPendingPulse;
        _softStartResetPendingPulse = false;

        return new PanelInputs(mainMode, subMode, startPulse, chkSoftEms.Checked);
    }

    // ===== 輪詢與通訊邏輯 =====

    private void ChkAutoPoll_CheckedChanged(object? sender, EventArgs e)
    {
        if (_plcClient is { IsConnected: true })
        {
            if (chkAutoPoll.Checked)
            {
                pollTimer.Start();
            }
            else
            {
                pollTimer.Stop();
            }
        }
    }

    private void NudPollInterval_ValueChanged(object? sender, EventArgs e)
    {
        pollTimer.Interval = (int)nudPollInterval.Value;
    }

    private async void BtnReadOnce_Click(object? sender, EventArgs e)
    {
        await PollOnceAsync();
    }

    private async void PollTimer_Tick(object? sender, EventArgs e)
    {
        await PollOnceAsync();
    }

    private async Task PollOnceAsync()
    {
        if (_isPollingBusy || _plcClient is not { IsConnected: true })
        {
            return;
        }

        _isPollingBusy = true;
        try
        {
            // S1 推料期間略過重複 ReadY，全力高速讀取 X0~X17 以精準捕捉 X10 的兩次脈衝
            bool isFastScanS1 = _autoControlEnabled
                             && _mech03Controller.CurrentState == MachineState.Work_S1_PushOut;

            bool[] xStates = await _plcClient.ReadX0ToX17Async();
            Array.Copy(xStates, _currentXStates, Fx3uProtocol.PointCount);

            if (!isFastScanS1)
            {
                bool[] yStates = await _plcClient.ReadY0ToY17Async();
                Array.Copy(yStates, _currentYStates, Fx3uProtocol.PointCount);
            }

            ApplyXStatesToUi(_currentXStates);

            // 若啟用自動控制，執行一次狀態機掃描並僅針對差異點位同步強制輸出 Y
            if (_autoControlEnabled)
            {
                PanelInputs panelInputs = ReadCurrentPanelInputs();
                Mech03Snapshot snapshot = _mech03Controller.Step(_currentXStates, panelInputs, DateTimeOffset.Now);

                // 若軟體脈衝已消耗，立即再執行一次無按鍵狀態更新 _prevStartReset=false，確保下次點擊一定產生上升緣
                if (panelInputs.StartResetPressed && rdoSoftwarePanel.Checked)
                {
                    snapshot = _mech03Controller.Step(
                        _currentXStates,
                        panelInputs with { StartResetPressed = false },
                        DateTimeOffset.Now);
                }

                await SyncDesiredYOutputsAsync(snapshot.DesiredY, skipRefreshRead: isFastScanS1);
                _lastPanelInputs = panelInputs;
                _lastAutoSnapshot = snapshot;
                ApplyAutoSnapshotToUi(snapshot);
                UpdateWorkflowWindow();

                // S1 推料期間自動切到極速 15ms 輪詢間隔，離開 S1 立即恢復使用者設定間隔
                int targetInterval = snapshot.State == MachineState.Work_S1_PushOut
                    ? 15
                    : (int)nudPollInterval.Value;
                if (pollTimer.Interval != targetInterval)
                {
                    pollTimer.Interval = targetInterval;
                }
            }

            ApplyYStatesToUi(_currentYStates);

            lblConnectionStatus.Text = $"狀態：已連線 — {_plcClient.ConnectionInfo}（更新：{DateTime.Now:HH:mm:ss.f}）";
            lblConnectionStatus.ForeColor = Color.FromArgb(21, 128, 61);
        }
        catch (Exception ex)
        {
            lblConnectionStatus.Text = $"狀態：通訊異常 — {ex.Message}";
            lblConnectionStatus.ForeColor = Color.FromArgb(220, 38, 38);
            AppendLog($"[錯誤] 讀取或同步失敗：{ex.Message}");
        }
        finally
        {
            _isPollingBusy = false;
        }
    }

    private async Task SyncDesiredYOutputsAsync(bool[] desiredY, bool skipRefreshRead = false)
    {
        if (_plcClient is not { IsConnected: true })
        {
            return;
        }

        bool anyChanged = false;
        for (int i = 0; i < Fx3uProtocol.PointCount; i++)
        {
            // Y2 本機台無功能，略過控制
            if (i == Mech03IoMap.Y2_AuxLock_Unused)
            {
                continue;
            }

            if (desiredY[i] != _currentYStates[i])
            {
                bool ack = await _plcClient.ForceYAsync(i, desiredY[i]);
                if (ack)
                {
                    _currentYStates[i] = desiredY[i];
                    anyChanged = true;
                }
            }
        }

        if (anyChanged && !skipRefreshRead)
        {
            bool[] refreshedY = await _plcClient.ReadY0ToY17Async();
            Array.Copy(refreshedY, _currentYStates, Fx3uProtocol.PointCount);
        }
    }

    private void ApplyAutoSnapshotToUi(Mech03Snapshot snapshot)
    {
        lblCurrentStateValue.Text = snapshot.StateDisplayName;
        lblCurrentStateValue.ForeColor = snapshot.State == MachineState.EmergencyStop
            ? Color.FromArgb(220, 38, 38)
            : snapshot.State == MachineState.Standby
                ? Color.FromArgb(21, 128, 61)
                : Color.FromArgb(30, 64, 175);

        lblStatusDetail.Text = snapshot.StatusMessage;

        lblOriginBadge.Text = snapshot.IsAtOrigin ? "機械原點：已到位" : "機械原點：未到位";
        lblOriginBadge.BackColor = snapshot.IsAtOrigin
            ? Color.FromArgb(220, 252, 231)
            : Color.FromArgb(254, 243, 199);
        lblOriginBadge.ForeColor = snapshot.IsAtOrigin
            ? Color.FromArgb(21, 128, 61)
            : Color.FromArgb(180, 83, 9);

        lblCycleCounter.Text = $"完成件數：{snapshot.CompletedCycles} / {snapshot.TargetCycles}";
        lblDirectionInfo.Text = snapshot.PickDirectionPlus90 switch
        {
            true => "開口朝左 (+90°, X10<2次)",
            false => "開口朝右 (-90°, X10>=2次)",
            null => "料件方向：尚未判別"
        };

        if (!string.IsNullOrWhiteSpace(snapshot.DirectionDecisionLog))
        {
            AppendLog(snapshot.DirectionDecisionLog);
        }

        int stepIdx = snapshot.State switch
        {
            MachineState.Standby => 0,
            MachineState.Work_S1_PushOut => 1,
            MachineState.Work_S2_RotateToPick => 2,
            MachineState.Work_S3_LiftDown => 3,
            MachineState.Work_S4_VacuumPick => 4,
            MachineState.Work_S5_LiftUpAndRetract => 5,
            MachineState.Work_S6_RotateToZero => 6,
            MachineState.Work_S7_ReleasePart => 7,
            _ => -1
        };

        if (stepIdx >= 0 && stepIdx < lstWorkflowSteps.Items.Count)
        {
            lstWorkflowSteps.SelectedIndex = stepIdx;
        }
        else
        {
            lstWorkflowSteps.ClearSelected();
        }

        if (_lastLoggedAutoState != snapshot.State)
        {
            _lastLoggedAutoState = snapshot.State;
            AppendLog($"[狀態切換] {snapshot.StateDisplayName} — {snapshot.StatusMessage}");
        }
    }

    private async void YButton_Click(object? sender, EventArgs e)
    {
        if (_autoControlEnabled)
        {
            return;
        }

        if (sender is not Button btn || btn.Tag is not int pointIndex)
        {
            return;
        }

        if (_plcClient is not { IsConnected: true })
        {
            return;
        }

        // 依需求：畫面上會記錄目前讀取到的 Y 狀態，目前 OFF 就送 ON，反之送 OFF
        bool targetOn = !_currentYStates[pointIndex];
        string yName = Fx3uProtocol.GetPointName('Y', pointIndex);

        btn.Enabled = false;
        try
        {
            bool ack = await _plcClient.ForceYAsync(pointIndex, targetOn);
            if (!ack)
            {
                AppendLog($"[警告] 強制 {yName} {(targetOn ? "ON" : "OFF")} 未收到 PLC ACK 回應。");
                return;
            }

            bool[] latestY = await _plcClient.ReadY0ToY17Async();
            Array.Copy(latestY, _currentYStates, Fx3uProtocol.PointCount);
            ApplyYStatesToUi(_currentYStates);
        }
        catch (Exception ex)
        {
            AppendLog($"[錯誤] 強制 {yName} 失敗：{ex.Message}");
            MessageBox.Show($"強制 {yName} 失敗：\n{ex.Message}", "通訊錯誤", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            UpdateManualYButtonsEnabled();
        }
    }

    private async void XLamp_Click(object? sender, EventArgs e)
    {
        if (_plcClient is not Fx3uSimulatorClient simulator || !simulator.IsConnected)
        {
            return;
        }

        if (sender is Control ctrl && ctrl.Tag is int pointIndex)
        {
            simulator.ToggleSimulatedX(pointIndex);
            await PollOnceAsync();
        }
    }

    private void ApplyXStatesToUi(bool[] states)
    {
        for (int i = 0; i < Fx3uProtocol.PointCount; i++)
        {
            _xLamps[i].IsOn = states[i];
        }

        for (int i = 0; i < _autoSensorLamps.Length; i++)
        {
            _autoSensorLamps[i].IsOn = states[i];
        }
    }

    private void ApplyYStatesToUi(bool[] states)
    {
        for (int i = 0; i < Fx3uProtocol.PointCount; i++)
        {
            bool isOn = states[i];
            string yName = Fx3uProtocol.GetPointName('Y', i);

            _yLamps[i].IsOn = isOn;
            _yButtons[i].Text = isOn ? $"{yName} ON" : $"{yName} OFF";
            _yButtons[i].BackColor = isOn
                ? Color.FromArgb(34, 197, 94)
                : Color.FromArgb(226, 232, 240);
            _yButtons[i].ForeColor = isOn
                ? Color.White
                : Color.FromArgb(30, 41, 59);
        }

        lampPanelRL.IsOn = states[Mech03IoMap.Y15_RedLamp_RL];
        lampPanelYL.IsOn = states[Mech03IoMap.Y16_YellowLamp_YL];
        lampPanelGL.IsOn = states[Mech03IoMap.Y17_GreenLamp_GL];
    }

    private void OnPlcRawLogEmitted(string message)
    {
        bool isPollPacket = message.Contains("Read X0~X17", StringComparison.Ordinal)
                         || message.Contains("Read Y0~Y17", StringComparison.Ordinal);

        if (isPollPacket && !chkVerboseLog.Checked)
        {
            return;
        }

        AppendLog(message);
    }

    private void AppendLog(string message)
    {
        if (IsDisposed)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(() => AppendLog(message));
            return;
        }

        string line = $"[{DateTime.Now:HH:mm:ss.fff}] {message}";
        if (txtLog.Lines.Length >= MaxLogLines)
        {
            txtLog.Lines = txtLog.Lines.Skip(MaxLogLines / 3).Append(line).ToArray();
        }
        else
        {
            txtLog.AppendText(line + Environment.NewLine);
        }

        txtLog.SelectionStart = txtLog.TextLength;
        txtLog.ScrollToCaret();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        DisconnectPlc();
        base.OnFormClosing(e);
    }
}
