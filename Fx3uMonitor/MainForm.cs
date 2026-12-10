using Fx3uMonitor.Plc;

namespace Fx3uMonitor;

public partial class MainForm : Form
{
    private const int MaxLogLines = 300;

    private IFx3uPlcClient? _plcClient;
    private readonly bool[] _currentXStates = new bool[Fx3uProtocol.PointCount];
    private readonly bool[] _currentYStates = new bool[Fx3uProtocol.PointCount];
    private bool _isPollingBusy;

    public MainForm()
    {
        InitializeComponent();
        RefreshAvailablePorts();
        UpdateConnectionUiState(false);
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

        foreach (var lamp in _xLamps)
        {
            lamp.Cursor = !isSerial && isConnected ? Cursors.Hand : Cursors.Default;
        }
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

        foreach (var btn in _yButtons)
        {
            btn.Enabled = connected;
        }

        bool canClickX = connected && _plcClient is Fx3uSimulatorClient;
        foreach (var lamp in _xLamps)
        {
            lamp.Cursor = canClickX ? Cursors.Hand : Cursors.Default;
        }

        lblSimulatorHint.Visible = rdoSimulatorMode.Checked;
    }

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
            bool[] xStates = await _plcClient.ReadX0ToX17Async();
            bool[] yStates = await _plcClient.ReadY0ToY17Async();

            Array.Copy(xStates, _currentXStates, Fx3uProtocol.PointCount);
            Array.Copy(yStates, _currentYStates, Fx3uProtocol.PointCount);

            ApplyXStatesToUi(_currentXStates);
            ApplyYStatesToUi(_currentYStates);

            lblConnectionStatus.Text = $"狀態：已連線 — {_plcClient.ConnectionInfo}（更新：{DateTime.Now:HH:mm:ss.f}）";
            lblConnectionStatus.ForeColor = Color.FromArgb(21, 128, 61);
        }
        catch (Exception ex)
        {
            lblConnectionStatus.Text = $"狀態：通訊異常 — {ex.Message}";
            lblConnectionStatus.ForeColor = Color.FromArgb(220, 38, 38);
            AppendLog($"[錯誤] 讀取失敗：{ex.Message}");
        }
        finally
        {
            _isPollingBusy = false;
        }
    }

    private async void YButton_Click(object? sender, EventArgs e)
    {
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

            // 寫入成功後立即回讀一次 Y 狀態，確保畫面燈號與實體 PLC 同步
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
            if (_plcClient is { IsConnected: true })
            {
                btn.Enabled = true;
            }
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
    }

    private void OnPlcRawLogEmitted(string message)
    {
        // 避免高頻輪詢洗版，除非使用者勾選「顯示輪詢詳細封包」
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
