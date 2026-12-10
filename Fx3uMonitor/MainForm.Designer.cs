#nullable enable

using Fx3uMonitor.Controls;

namespace Fx3uMonitor;

partial class MainForm
{
    private System.ComponentModel.IContainer? components;

    private Panel pnlTopBar = null!;
    private RadioButton rdoSerialMode = null!;
    private RadioButton rdoSimulatorMode = null!;
    private Label lblPort = null!;
    private ComboBox cboPorts = null!;
    private Button btnRefreshPorts = null!;
    private Label lblSerialParams = null!;
    private Button btnConnect = null!;
    private CheckBox chkAutoPoll = null!;
    private Label lblPollInterval = null!;
    private NumericUpDown nudPollInterval = null!;
    private Button btnReadOnce = null!;
    private Label lblConnectionStatus = null!;

    private GroupBox grpInputs = null!;
    private TableLayoutPanel tblInputs = null!;
    private Label lblSimulatorHint = null!;

    private GroupBox grpOutputs = null!;
    private TableLayoutPanel tblOutputs = null!;

    private GroupBox grpLog = null!;
    private CheckBox chkVerboseLog = null!;
    private Button btnClearLog = null!;
    private TextBox txtLog = null!;

    private System.Windows.Forms.Timer pollTimer = null!;

    private readonly IndicatorLamp[] _xLamps = new IndicatorLamp[16];
    private readonly IndicatorLamp[] _yLamps = new IndicatorLamp[16];
    private readonly Button[] _yButtons = new Button[16];

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            components?.Dispose();
            _plcClient?.Dispose();
        }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        pollTimer = new System.Windows.Forms.Timer(components);

        SuspendLayout();

        Text = "三菱 PLC FX3U 機台監控系統 (X0~X17 / Y0~Y17)";
        ClientSize = new Size(1040, 780);
        MinimumSize = new Size(980, 740);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(241, 245, 249);
        Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Regular);

        // ===== 頂部連線與輪詢控制列 =====
        pnlTopBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 96,
            BackColor = Color.White,
            Padding = new Padding(14, 10, 14, 10)
        };

        rdoSerialMode = new RadioButton
        {
            Text = "實體 PLC (Serial Port)",
            Location = new Point(16, 14),
            AutoSize = true,
            Checked = true,
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold)
        };
        rdoSerialMode.CheckedChanged += ConnectionMode_CheckedChanged;

        rdoSimulatorMode = new RadioButton
        {
            Text = "模擬器模式 (無硬體測試)",
            Location = new Point(200, 14),
            AutoSize = true,
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold),
            ForeColor = Color.FromArgb(37, 99, 235)
        };
        rdoSimulatorMode.CheckedChanged += ConnectionMode_CheckedChanged;

        lblPort = new Label
        {
            Text = "COM Port:",
            Location = new Point(415, 16),
            AutoSize = true
        };

        cboPorts = new ComboBox
        {
            Location = new Point(492, 12),
            Width = 105,
            DropDownStyle = ComboBoxStyle.DropDownList
        };

        btnRefreshPorts = new Button
        {
            Text = "重新整理",
            Location = new Point(604, 11),
            Size = new Size(82, 28),
            FlatStyle = FlatStyle.System
        };
        btnRefreshPorts.Click += BtnRefreshPorts_Click;

        lblSerialParams = new Label
        {
            Text = "固定參數: 9600, 7, Even, 1",
            Location = new Point(698, 16),
            AutoSize = true,
            ForeColor = Color.FromArgb(71, 85, 105)
        };

        btnConnect = new Button
        {
            Text = "連線",
            Location = new Point(892, 10),
            Size = new Size(124, 34),
            BackColor = Color.FromArgb(37, 99, 235),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 10F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnConnect.FlatAppearance.BorderSize = 0;
        btnConnect.Click += BtnConnect_Click;

        chkAutoPoll = new CheckBox
        {
            Text = "自動定時輪詢",
            Location = new Point(16, 56),
            AutoSize = true,
            Checked = true
        };
        chkAutoPoll.CheckedChanged += ChkAutoPoll_CheckedChanged;

        lblPollInterval = new Label
        {
            Text = "輪詢間隔 (ms):",
            Location = new Point(142, 58),
            AutoSize = true
        };

        nudPollInterval = new NumericUpDown
        {
            Location = new Point(246, 54),
            Width = 76,
            Minimum = 100,
            Maximum = 2000,
            Increment = 50,
            Value = 200
        };
        nudPollInterval.ValueChanged += NudPollInterval_ValueChanged;

        btnReadOnce = new Button
        {
            Text = "單次讀取 X/Y",
            Location = new Point(336, 52),
            Size = new Size(116, 28),
            Enabled = false,
            FlatStyle = FlatStyle.System
        };
        btnReadOnce.Click += BtnReadOnce_Click;

        lblConnectionStatus = new Label
        {
            Text = "狀態：尚未連線",
            Location = new Point(472, 57),
            Size = new Size(540, 24),
            ForeColor = Color.FromArgb(100, 116, 139),
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold)
        };

        pnlTopBar.Controls.AddRange(
        [
            rdoSerialMode, rdoSimulatorMode, lblPort, cboPorts, btnRefreshPorts,
            lblSerialParams, btnConnect, chkAutoPoll, lblPollInterval,
            nudPollInterval, btnReadOnce, lblConnectionStatus
        ]);

        // ===== 輸入監控區 (X0~X7, X10~X17) =====
        grpInputs = new GroupBox
        {
            Text = "輸入接點狀態監控 (X0~X7 / X10~X17) — 16 點",
            Location = new Point(16, 108),
            Size = new Size(1008, 196),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = Color.White,
            Font = new Font("Microsoft JhengHei UI", 10F, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42)
        };

        lblSimulatorHint = new Label
        {
            Text = "提示：模擬器模式下，可直接點擊下方 X 指示燈模擬外部輸入訊號 ON/OFF。",
            Location = new Point(390, 2),
            AutoSize = true,
            Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Regular),
            ForeColor = Color.FromArgb(37, 99, 235),
            Visible = false
        };

        tblInputs = new TableLayoutPanel
        {
            Location = new Point(14, 26),
            Size = new Size(980, 158),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            ColumnCount = 8,
            RowCount = 2,
            BackColor = Color.White
        };

        for (int col = 0; col < 8; col++)
        {
            tblInputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12.5F));
        }
        tblInputs.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        tblInputs.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));

        for (int i = 0; i < 16; i++)
        {
            int index = i;
            var lamp = new IndicatorLamp
            {
                LabelText = Plc.Fx3uProtocol.GetPointName('X', index),
                Anchor = AnchorStyles.None,
                Size = new Size(86, 68),
                Tag = index
            };
            lamp.Click += XLamp_Click;
            _xLamps[index] = lamp;
            tblInputs.Controls.Add(lamp, i % 8, i / 8);
        }

        grpInputs.Controls.Add(lblSimulatorHint);
        grpInputs.Controls.Add(tblInputs);

        // ===== 輸出監控與強制控制區 (Y0~Y7, Y10~Y17) =====
        grpOutputs = new GroupBox
        {
            Text = "輸出接點狀態監控與強制控制 (Y0~Y7 / Y10~Y17) — 16 點",
            Location = new Point(16, 316),
            Size = new Size(1008, 286),
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = Color.White,
            Font = new Font("Microsoft JhengHei UI", 10F, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42)
        };

        tblOutputs = new TableLayoutPanel
        {
            Location = new Point(14, 28),
            Size = new Size(980, 246),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            ColumnCount = 8,
            RowCount = 2,
            BackColor = Color.White
        };

        for (int col = 0; col < 8; col++)
        {
            tblOutputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12.5F));
        }
        tblOutputs.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        tblOutputs.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));

        for (int i = 0; i < 16; i++)
        {
            int index = i;
            string yName = Plc.Fx3uProtocol.GetPointName('Y', index);

            var cellPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(4),
                BackColor = Color.FromArgb(248, 250, 252)
            };

            var lamp = new IndicatorLamp
            {
                LabelText = yName,
                Size = new Size(86, 64),
                Location = new Point(14, 4)
            };

            var btn = new Button
            {
                Text = $"{yName} OFF",
                Size = new Size(96, 34),
                Location = new Point(9, 72),
                Tag = index,
                Enabled = false,
                BackColor = Color.FromArgb(226, 232, 240),
                ForeColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderColor = Color.FromArgb(148, 163, 184);
            btn.Click += YButton_Click;

            cellPanel.Controls.Add(lamp);
            cellPanel.Controls.Add(btn);

            _yLamps[index] = lamp;
            _yButtons[index] = btn;
            tblOutputs.Controls.Add(cellPanel, i % 8, i / 8);
        }

        grpOutputs.Controls.Add(tblOutputs);

        // ===== 底部通訊紀錄區 =====
        grpLog = new GroupBox
        {
            Text = "通訊紀錄 (TX / RX Hex 封包)",
            Location = new Point(16, 614),
            Size = new Size(1008, 152),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            BackColor = Color.White,
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold)
        };

        chkVerboseLog = new CheckBox
        {
            Text = "顯示輪詢詳細封包",
            Location = new Point(220, 0),
            AutoSize = true,
            Checked = false,
            Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Regular)
        };

        btnClearLog = new Button
        {
            Text = "清除紀錄",
            Location = new Point(912, 18),
            Size = new Size(82, 26),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Regular)
        };
        btnClearLog.Click += (_, _) => txtLog.Clear();

        txtLog = new TextBox
        {
            Location = new Point(14, 48),
            Size = new Size(980, 92),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Color.FromArgb(15, 23, 42),
            ForeColor = Color.FromArgb(226, 232, 240),
            Font = new Font("Consolas", 9F, FontStyle.Regular)
        };

        grpLog.Controls.AddRange([chkVerboseLog, btnClearLog, txtLog]);

        // 輪詢計時器
        pollTimer.Interval = 200;
        pollTimer.Tick += PollTimer_Tick;

        Controls.AddRange([pnlTopBar, grpInputs, grpOutputs, grpLog]);

        ResumeLayout(false);
    }
}
