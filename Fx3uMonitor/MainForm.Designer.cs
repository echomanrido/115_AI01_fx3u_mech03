#nullable enable

using Fx3uMonitor.Automation;
using Fx3uMonitor.Controls;

namespace Fx3uMonitor;

partial class MainForm
{
    private System.ComponentModel.IContainer? components;
    private ToolTip toolTip = null!;

    // ===== 頂部共用連線列 =====
    private Panel pnlTopBar = null!;
    private RadioButton rdoSerialMode = null!;
    private RadioButton rdoSimulatorMode = null!;
    private Label lblPort = null!;
    private ComboBox cboPorts = null!;
    private Button btnRefreshPorts = null!;
    private Label lblSerialParams = null!;
    private Label lblSimSpeed = null!;
    private NumericUpDown nudSimSpeed = null!;
    private Button btnConnect = null!;
    private CheckBox chkAutoPoll = null!;
    private Label lblPollInterval = null!;
    private NumericUpDown nudPollInterval = null!;
    private Button btnReadOnce = null!;
    private Button btnOpenDigitalTwin = null!;
    private Button btnOpenVision = null!;
    private Button btnOpenSourceWindow = null!;
    private Button btnOpenWorkflowWindow = null!;
    private Label lblConnectionStatus = null!;

    // ===== 主分頁容器 =====
    private TabControl tabMain = null!;
    private TabPage tabManual = null!;
    private TabPage tabAuto = null!;
    private TabPage tabVision = null!;
    private TabPage tabWebServer = null!;
    private TabPage tabEpson = null!;
    private TabPage tabOllama = null!;
    private TabPage tabAnythingLlm = null!;
    private TabPage tabLmStudio = null!;
    private TabPage tabGemini = null!;

    // ===== 頁籤 9：RESTful API (Gemini) =====
    private TextBox txtGeminiBaseUrl = null!;
    private TextBox txtGeminiApiKey = null!;
    private CheckBox chkGeminiShowKey = null!;
    private ComboBox cboGeminiModel = null!;
    private ComboBox cboGeminiMethod = null!;
    private ComboBox cboGeminiEndpoint = null!;
    private Button btnGeminiPresetModels = null!;
    private Button btnGeminiPresetGenerate = null!;
    private Button btnGeminiSend = null!;
    private Button btnGeminiClear = null!;
    private Label lblGeminiStatus = null!;
    private TextBox txtGeminiRequestBody = null!;
    private TextBox txtGeminiSummary = null!;
    private TextBox txtGeminiResponseRaw = null!;

    // ===== 頁籤 8：RESTful API (LM Studio) =====
    private TextBox txtLmStudioBaseUrl = null!;
    private ComboBox cboLmStudioModel = null!;
    private ComboBox cboLmStudioMethod = null!;
    private ComboBox cboLmStudioEndpoint = null!;
    private Button btnLmStudioPresetModels = null!;
    private Button btnLmStudioPresetChat = null!;
    private Button btnLmStudioPresetCompletions = null!;
    private Button btnLmStudioSend = null!;
    private Button btnLmStudioClear = null!;
    private Label lblLmStudioStatus = null!;
    private TextBox txtLmStudioRequestBody = null!;
    private TextBox txtLmStudioSummary = null!;
    private TextBox txtLmStudioResponseRaw = null!;

    // ===== 頁籤 7：RESTful API (AnythingLLM) =====
    private TextBox txtAnyLlmBaseUrl = null!;
    private TextBox txtAnyLlmApiKey = null!;
    private CheckBox chkAnyLlmShowKey = null!;
    private ComboBox cboAnyLlmWorkspace = null!;
    private ComboBox cboAnyLlmMethod = null!;
    private ComboBox cboAnyLlmEndpoint = null!;
    private Button btnAnyLlmPresetAuth = null!;
    private Button btnAnyLlmPresetWorkspaces = null!;
    private Button btnAnyLlmPresetChat = null!;
    private Button btnAnyLlmSend = null!;
    private Button btnAnyLlmClear = null!;
    private Label lblAnyLlmStatus = null!;
    private TextBox txtAnyLlmRequestBody = null!;
    private TextBox txtAnyLlmSummary = null!;
    private TextBox txtAnyLlmResponseRaw = null!;

    // ===== 頁籤 6：RESTful API (Ollama) =====
    private TextBox txtOllamaBaseUrl = null!;
    private ComboBox cboOllamaMethod = null!;
    private ComboBox cboOllamaEndpoint = null!;
    private ComboBox cboOllamaModel = null!;
    private Button btnOllamaPresetTags = null!;
    private Button btnOllamaPresetGenerate = null!;
    private Button btnOllamaPresetChat = null!;
    private Button btnOllamaSend = null!;
    private Button btnOllamaClear = null!;
    private Label lblOllamaStatus = null!;
    private TextBox txtOllamaRequestBody = null!;
    private TextBox txtOllamaSummary = null!;
    private TextBox txtOllamaResponseRaw = null!;

    // ===== 頁籤 5：Epson RC+ 7.0 (C4 入料與數位孿生續動) =====
    private TextBox txtEpsonHost = null!;
    private NumericUpDown nudEpsonPort = null!;
    private Button btnEpsonConnect = null!;
    private Label lblEpsonStatus = null!;
    private CheckBox chkEpsonAutoContinue = null!;
    private Label lblEpsonLastFed = null!;
    private Button btnEpsonYellowLeft = null!;
    private Button btnEpsonYellowRight = null!;
    private Button btnEpsonSilverLeft = null!;
    private Button btnEpsonSilverRight = null!;
    private Button btnEpsonFeedAll = null!;
    private Button btnEpsonHome = null!;
    private Button btnEpsonVisOn = null!;
    private Button btnEpsonVisOff = null!;
    private Button btnEpsonVisCompare = null!;
    private Button btnEpsonVisClear = null!;
    private Label lblEpsonTopVisionBadge = null!;
    private ListView lvwEpsonVisionResults = null!;

    // ===== 頁籤 4：Web Server (HTTPS 網路連線) =====
    private NumericUpDown nudWebHttpPort = null!;
    private CheckBox chkWebEnableHttps = null!;
    private NumericUpDown nudWebHttpsPort = null!;
    private CheckBox chkWebListenLan = null!;
    private Button btnWebServerToggle = null!;
    private Button btnWebOpenSelectedUrl = null!;
    private Button btnWebCopySelectedUrl = null!;
    private Label lblWebServerStatus = null!;
    private ListBox lstWebServerUrls = null!;

    // ===== 頁籤 3：視覺辨識 (Step 4) =====
    private Label lblVisionModelUrl = null!;
    private Label lblVisionCurrentLabel = null!;
    private Label lblVisionConfidence = null!;
    private Label lblVisionFeedCount = null!;
    private Label lblVisionControlState = null!;
    private IndicatorLamp lampVisionRed = null!;
    private IndicatorLamp lampVisionYellow = null!;
    private IndicatorLamp lampVisionGreen = null!;
    private Button btnVisionOpenBrowser = null!;
    private Button btnVisionOpen3D = null!;
    private Button btnVisionSimYellow = null!;
    private Button btnVisionSimSilver = null!;
    private Button btnVisionSimNull = null!;
    private Button btnVisionReleaseControl = null!;

    // ===== 頁籤 1：手動 I/O 監控 (Step 1) =====
    private GroupBox grpInputs = null!;
    private TableLayoutPanel tblInputs = null!;
    private Label lblSimulatorHint = null!;
    private GroupBox grpOutputs = null!;
    private TableLayoutPanel tblOutputs = null!;

    // ===== 頁籤 2：機丙第三題自動控制 (Step 2) =====
    private GroupBox grpAutoControl = null!;
    private Button btnToggleAuto = null!;
    private Button btnTestPusherDirection = null!;
    private RadioButton rdoHardwarePanel = null!;
    private RadioButton rdoSoftwarePanel = null!;
    private Label lblAutoHint = null!;

    private GroupBox grpSoftPanel = null!;
    private GroupBox grpCos1 = null!;
    private RadioButton rdoCos1Homing = null!;
    private RadioButton rdoCos1Work = null!;
    private GroupBox grpCos2 = null!;
    private RadioButton rdoCos2Single = null!;
    private RadioButton rdoCos2Continuous = null!;
    private RadioButton rdoCos2Tuning = null!;
    private Button btnSoftStartReset = null!;
    private CheckBox chkSoftEms = null!;
    private IndicatorLamp lampPanelRL = null!;
    private IndicatorLamp lampPanelYL = null!;
    private IndicatorLamp lampPanelGL = null!;

    private GroupBox grpAutoStatus = null!;
    private Label lblCurrentStateTitle = null!;
    private Label lblCurrentStateValue = null!;
    private Label lblStatusDetail = null!;
    private Label lblOriginBadge = null!;
    private Label lblCycleCounter = null!;
    private Label lblDirectionInfo = null!;
    private ListBox lstWorkflowSteps = null!;

    private GroupBox grpAutoSensors = null!;
    private TableLayoutPanel tblAutoSensors = null!;
    private readonly IndicatorLamp[] _autoSensorLamps = new IndicatorLamp[9];

    // ===== 頁籤 2 下方：本地端模型聯動 (完成出料自動送出) =====
    private GroupBox grpAutoLocalLlm = null!;
    private CheckBox chkAutoLlmOllama = null!;
    private CheckBox chkAutoLlmAnythingLlm = null!;
    private CheckBox chkAutoLlmLmStudio = null!;
    private CheckBox chkAutoLlmGemini = null!;
    private TextBox txtAutoLlmMessage = null!;
    private TextBox txtAutoLlmReply = null!;
    private Button btnAutoLlmTestSend = null!;
    private Button btnAutoLlmShowReply = null!;
    private Button btnAutoLlmClearReply = null!;
    private Label lblAutoLlmStatus = null!; // X0~X7 + X10

    // ===== 底部共用通訊紀錄區 =====
    private GroupBox grpLog = null!;
    private CheckBox chkVerboseLog = null!;
    private Button btnCopyMainLog = null!;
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
            _digitalTwinServer?.Dispose();
            _epsonClient.Dispose();
            _plcClient?.Dispose();
        }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        pollTimer = new System.Windows.Forms.Timer(components);
        toolTip = new ToolTip(components);

        SuspendLayout();

        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "三菱 PLC FX3U 機台監控與機丙第三題自動控制系統";
        ClientSize = new Size(1120, 820);
        MinimumSize = new Size(960, 720);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(241, 245, 249);
        Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular);

        // ===== 1. 頂部共用連線列 (Dock = Top) =====
        pnlTopBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 92,
            BackColor = Color.White,
            Padding = new Padding(12, 8, 12, 8)
        };

        var topGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2
        };
        topGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        topGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 148F));
        topGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        topGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));

        var row1Flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0),
            Padding = new Padding(0, 4, 0, 0)
        };

        rdoSerialMode = new RadioButton
        {
            Text = "實體 PLC (Serial Port)",
            AutoSize = true,
            Checked = true,
            Margin = new Padding(0, 3, 12, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };
        rdoSerialMode.CheckedChanged += ConnectionMode_CheckedChanged;

        rdoSimulatorMode = new RadioButton
        {
            Text = "模擬器模式 (無硬體測試)",
            AutoSize = true,
            Margin = new Padding(0, 3, 18, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            ForeColor = Color.FromArgb(37, 99, 235)
        };
        rdoSimulatorMode.CheckedChanged += ConnectionMode_CheckedChanged;

        lblPort = new Label
        {
            Text = "COM Port:",
            AutoSize = true,
            Margin = new Padding(0, 5, 4, 0)
        };

        cboPorts = new ComboBox
        {
            Width = 96,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Margin = new Padding(0, 1, 6, 0)
        };

        btnRefreshPorts = new Button
        {
            Text = "重新整理",
            Size = new Size(78, 26),
            Margin = new Padding(0, 0, 14, 0),
            FlatStyle = FlatStyle.System
        };
        btnRefreshPorts.Click += BtnRefreshPorts_Click;

        lblSerialParams = new Label
        {
            Text = "9600, 7, Even, 1",
            AutoSize = true,
            Margin = new Padding(0, 5, 14, 0),
            ForeColor = Color.FromArgb(71, 85, 105)
        };

        lblSimSpeed = new Label
        {
            Text = "模擬速度(x):",
            AutoSize = true,
            Margin = new Padding(0, 5, 4, 0),
            ForeColor = Color.FromArgb(37, 99, 235),
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Bold)
        };

        nudSimSpeed = new NumericUpDown
        {
            Width = 60,
            DecimalPlaces = 1,
            Increment = 0.2M,
            Minimum = 0.2M,
            Maximum = 3.0M,
            Value = 1.0M,
            Margin = new Padding(0, 1, 0, 0)
        };
        nudSimSpeed.ValueChanged += NudSimSpeed_ValueChanged;
        toolTip.SetToolTip(nudSimSpeed, "調整 C# 虛擬機台模擬動作速度倍率（0.2x ~ 3.0x）");

        row1Flow.Controls.AddRange([rdoSerialMode, rdoSimulatorMode, lblPort, cboPorts, btnRefreshPorts, lblSerialParams, lblSimSpeed, nudSimSpeed]);

        btnConnect = new Button
        {
            Text = "連線",
            Dock = DockStyle.Fill,
            Margin = new Padding(6, 2, 0, 4),
            BackColor = Color.FromArgb(37, 99, 235),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnConnect.FlatAppearance.BorderSize = 0;
        btnConnect.Click += BtnConnect_Click;

        var row2Flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0),
            Padding = new Padding(0, 4, 0, 0)
        };

        chkAutoPoll = new CheckBox
        {
            Text = "自動定時輪詢",
            AutoSize = true,
            Checked = true,
            Margin = new Padding(0, 3, 12, 0)
        };
        chkAutoPoll.CheckedChanged += ChkAutoPoll_CheckedChanged;

        lblPollInterval = new Label
        {
            Text = "間隔(ms):",
            AutoSize = true,
            Margin = new Padding(0, 5, 4, 0)
        };

        nudPollInterval = new NumericUpDown
        {
            Width = 68,
            Minimum = 20,
            Maximum = 2000,
            Increment = 10,
            Value = 50,
            Margin = new Padding(0, 1, 10, 0)
        };
        nudPollInterval.ValueChanged += NudPollInterval_ValueChanged;

        btnReadOnce = new Button
        {
            Text = "單次讀取 X/Y",
            Size = new Size(106, 26),
            Enabled = false,
            Margin = new Padding(0, 0, 10, 0),
            FlatStyle = FlatStyle.System
        };
        btnReadOnce.Click += BtnReadOnce_Click;

        btnOpenDigitalTwin = new Button
        {
            Text = "3D 數位孿生",
            Size = new Size(112, 26),
            Margin = new Padding(0, 0, 14, 0),
            BackColor = Color.FromArgb(14, 116, 144),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnOpenDigitalTwin.FlatAppearance.BorderSize = 0;
        btnOpenDigitalTwin.Click += BtnOpenDigitalTwin_Click;
        toolTip.SetToolTip(btnOpenDigitalTwin, "啟動本機 3D 數位孿生伺服器並以瀏覽器開啟 http://localhost:5088/");

        btnOpenVision = new Button
        {
            Text = "視覺辨識 (AI)",
            Size = new Size(106, 26),
            Margin = new Padding(0, 0, 10, 0),
            BackColor = Color.FromArgb(217, 119, 6),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnOpenVision.FlatAppearance.BorderSize = 0;
        btnOpenVision.Click += BtnOpenVision_Click;
        toolTip.SetToolTip(btnOpenVision, "開啟 Google Teachable Machine 視覺鏡頭辨識畫面 http://localhost:5088/vision.html");

        btnOpenSourceWindow = new Button
        {
            Text = "程式碼追蹤",
            Size = new Size(102, 26),
            Margin = new Padding(0, 0, 12, 0),
            BackColor = Color.FromArgb(67, 56, 202),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnOpenSourceWindow.FlatAppearance.BorderSize = 0;
        btnOpenSourceWindow.Click += BtnOpenSourceWindow_Click;
        toolTip.SetToolTip(btnOpenSourceWindow, "開啟 C# (Mech03Controller.cs) / JS (Web3D/app.js) 即時程式碼反白追蹤視窗");

        lblConnectionStatus = new Label
        {
            Text = "狀態：尚未連線",
            AutoSize = true,
            Margin = new Padding(0, 5, 0, 0),
            ForeColor = Color.FromArgb(100, 116, 139),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };

        row2Flow.Controls.AddRange([chkAutoPoll, lblPollInterval, nudPollInterval, btnReadOnce, btnOpenDigitalTwin, btnOpenVision, btnOpenSourceWindow, lblConnectionStatus]);

        btnOpenWorkflowWindow = new Button
        {
            Text = "動作流程視窗",
            Dock = DockStyle.Fill,
            Margin = new Padding(6, 4, 0, 2),
            BackColor = Color.FromArgb(15, 23, 42),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnOpenWorkflowWindow.FlatAppearance.BorderSize = 0;
        btnOpenWorkflowWindow.Click += BtnOpenWorkflowWindow_Click;

        topGrid.Controls.Add(row1Flow, 0, 0);
        topGrid.Controls.Add(btnConnect, 1, 0);
        topGrid.Controls.Add(row2Flow, 0, 1);
        topGrid.Controls.Add(btnOpenWorkflowWindow, 1, 1);

        pnlTopBar.Controls.Add(topGrid);

        // ===== 2. 底部共用通訊紀錄區 (Dock = Bottom) =====
        grpLog = new GroupBox
        {
            Text = "通訊與控制紀錄 (TX / RX Hex 封包與狀態切換)",
            Dock = DockStyle.Bottom,
            Height = 138,
            Padding = new Padding(10, 6, 10, 8),
            BackColor = Color.White,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };

        var logHeaderPanel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 28
        };

        chkVerboseLog = new CheckBox
        {
            Text = "顯示輪詢詳細封包",
            AutoSize = true,
            Location = new Point(2, 4),
            Checked = false,
            Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Regular)
        };

        btnCopyMainLog = new Button
        {
            Text = "複製紀錄",
            Dock = DockStyle.Right,
            Width = 82,
            Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Regular)
        };
        btnCopyMainLog.Click += (_, _) =>
        {
            if (!string.IsNullOrEmpty(txtLog.Text))
            {
                Clipboard.SetText(txtLog.Text);
            }
        };

        btnClearLog = new Button
        {
            Text = "清除紀錄",
            Dock = DockStyle.Right,
            Width = 82,
            Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Regular)
        };
        btnClearLog.Click += (_, _) => txtLog.Clear();

        logHeaderPanel.Controls.Add(chkVerboseLog);
        logHeaderPanel.Controls.Add(btnCopyMainLog);
        logHeaderPanel.Controls.Add(btnClearLog);

        txtLog = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = Color.FromArgb(15, 23, 42),
            ForeColor = Color.FromArgb(226, 232, 240),
            Font = new Font("Consolas", 9F, FontStyle.Regular)
        };

        grpLog.Controls.Add(txtLog);
        grpLog.Controls.Add(logHeaderPanel);

        // ===== 3. 中間主分頁容器 (Dock = Fill) =====
        var pnlCenterHost = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(10, 8, 10, 8),
            BackColor = Color.FromArgb(241, 245, 249)
        };

        tabMain = new TabControl
        {
            Dock = DockStyle.Fill,
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold)
        };

        tabManual = new TabPage("手動 I/O 監控 (Step 1)")
        {
            BackColor = Color.FromArgb(241, 245, 249),
            Padding = new Padding(6)
        };

        tabAuto = new TabPage("機丙第三題自動控制 (Step 2)")
        {
            BackColor = Color.FromArgb(241, 245, 249),
            Padding = new Padding(6)
        };

        tabVision = new TabPage("視覺辨識 (Step 4)")
        {
            BackColor = Color.FromArgb(241, 245, 249),
            Padding = new Padding(10)
        };

        tabWebServer = new TabPage("Web Server (HTTPS)")
        {
            BackColor = Color.FromArgb(241, 245, 249),
            Padding = new Padding(10)
        };

        tabEpson = new TabPage("Epson RC+ 7.0 (C4 入料)")
        {
            BackColor = Color.FromArgb(241, 245, 249),
            Padding = new Padding(10)
        };

        tabOllama = new TabPage("RESTful API (Ollama)")
        {
            BackColor = Color.FromArgb(241, 245, 249),
            Padding = new Padding(10)
        };

        tabAnythingLlm = new TabPage("RESTful API (AnythingLLM)")
        {
            BackColor = Color.FromArgb(241, 245, 249),
            Padding = new Padding(10)
        };

        tabLmStudio = new TabPage("RESTful API (LM Studio)")
        {
            BackColor = Color.FromArgb(241, 245, 249),
            Padding = new Padding(10)
        };

        tabGemini = new TabPage("RESTful API (Gemini)")
        {
            BackColor = Color.FromArgb(241, 245, 249),
            Padding = new Padding(10)
        };

        BuildManualTab();
        BuildAutoTab();
        BuildVisionTab();
        BuildWebServerTab();
        BuildEpsonTab();
        BuildOllamaTab();
        BuildAnythingLlmTab();
        BuildLmStudioTab();
        BuildGeminiTab();

        tabMain.TabPages.Add(tabManual);
        tabMain.TabPages.Add(tabAuto);
        tabMain.TabPages.Add(tabVision);
        tabMain.TabPages.Add(tabWebServer);
        tabMain.TabPages.Add(tabEpson);
        tabMain.TabPages.Add(tabOllama);
        tabMain.TabPages.Add(tabAnythingLlm);
        tabMain.TabPages.Add(tabLmStudio);
        tabMain.TabPages.Add(tabGemini);
        pnlCenterHost.Controls.Add(tabMain);

        pollTimer.Interval = 50;
        pollTimer.Tick += PollTimer_Tick;

        // 注意 WinForms Dock 加入順序：先 Fill，再 Bottom / Top（反向決定 z-order 停靠優先序）
        Controls.Add(pnlCenterHost);
        Controls.Add(grpLog);
        Controls.Add(pnlTopBar);

        ResumeLayout(false);
    }

    private void BuildManualTab()
    {
        var manualLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        manualLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        manualLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 42F));
        manualLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 58F));

        // ===== 輸入監控區 (X0~X7, X10~X17) =====
        grpInputs = new GroupBox
        {
            Text = "輸入接點狀態監控 (X0~X7 / X10~X17) — 16 點",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 6),
            Padding = new Padding(8, 4, 8, 6),
            BackColor = Color.White,
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42)
        };

        lblSimulatorHint = new Label
        {
            Text = "提示：模擬器模式下，可直接點擊下方 X 指示燈模擬外部輸入訊號 ON/OFF。",
            Dock = DockStyle.Top,
            Height = 20,
            Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Regular),
            ForeColor = Color.FromArgb(37, 99, 235),
            Visible = false
        };

        tblInputs = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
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
            string xName = Plc.Fx3uProtocol.GetPointName('X', index);
            var lamp = new IndicatorLamp
            {
                LabelText = xName,
                Dock = DockStyle.Fill,
                Margin = new Padding(2),
                Tag = index
            };
            if (Mech03IoMap.XDescriptions.TryGetValue(index, out string? desc))
            {
                toolTip.SetToolTip(lamp, desc);
            }
            lamp.Click += XLamp_Click;
            _xLamps[index] = lamp;
            tblInputs.Controls.Add(lamp, i % 8, i / 8);
        }

        grpInputs.Controls.Add(tblInputs);
        grpInputs.Controls.Add(lblSimulatorHint);

        // ===== 輸出監控與強制控制區 (Y0~Y7, Y10~Y17) =====
        grpOutputs = new GroupBox
        {
            Text = "輸出接點狀態監控與強制控制 (Y0~Y7 / Y10~Y17) — 16 點",
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
            Padding = new Padding(8, 6, 8, 6),
            BackColor = Color.White,
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42)
        };

        tblOutputs = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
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

            var cellLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(3),
                Padding = new Padding(2),
                BackColor = Color.FromArgb(248, 250, 252)
            };
            cellLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            cellLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 64F));
            cellLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 36F));

            var lamp = new IndicatorLamp
            {
                LabelText = yName,
                Dock = DockStyle.Fill,
                Margin = new Padding(0)
            };

            var btn = new Button
            {
                Text = $"{yName} OFF",
                Dock = DockStyle.Fill,
                Margin = new Padding(4, 2, 4, 4),
                Tag = index,
                Enabled = false,
                BackColor = Color.FromArgb(226, 232, 240),
                ForeColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderColor = Color.FromArgb(148, 163, 184);
            btn.Click += YButton_Click;

            if (Mech03IoMap.YDescriptions.TryGetValue(index, out string? desc))
            {
                toolTip.SetToolTip(lamp, desc);
                toolTip.SetToolTip(btn, desc);
            }

            cellLayout.Controls.Add(lamp, 0, 0);
            cellLayout.Controls.Add(btn, 0, 1);

            _yLamps[index] = lamp;
            _yButtons[index] = btn;
            tblOutputs.Controls.Add(cellLayout, i % 8, i / 8);
        }

        grpOutputs.Controls.Add(tblOutputs);

        manualLayout.Controls.Add(grpInputs, 0, 0);
        manualLayout.Controls.Add(grpOutputs, 0, 1);
        tabManual.Controls.Add(manualLayout);
    }

    private void BuildAutoTab()
    {
        var autoRoot = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3
        };
        autoRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        autoRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 74F));
        autoRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 26F));
        autoRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 158F));

        // 上半部：左（控制與面板） + 右（狀態與步序）
        var upperSplit = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 6)
        };
        upperSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48F));
        upperSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52F));
        upperSplit.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        // 左側：上（主開關）+ 下（軟體面板與三色燈）
        var leftStack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 6, 0)
        };
        leftStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        leftStack.RowStyles.Add(new RowStyle(SizeType.Absolute, 102F));
        leftStack.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        // ===== 左上：自動控制啟停 =====
        grpAutoControl = new GroupBox
        {
            Text = "自動控制主控開關 (C# 狀態機主導 X0~X17 -> Y0~Y17)",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 6),
            Padding = new Padding(8, 4, 8, 4),
            BackColor = Color.White,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };

        var autoCtrlGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 2
        };
        autoCtrlGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 134F));
        autoCtrlGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 128F));
        autoCtrlGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        autoCtrlGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 68F));
        autoCtrlGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 32F));

        btnToggleAuto = new Button
        {
            Text = "啟動自動控制",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 2, 6, 2),
            Enabled = false,
            BackColor = Color.FromArgb(16, 185, 129),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9.2F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnToggleAuto.FlatAppearance.BorderSize = 0;
        btnToggleAuto.Click += BtnToggleAuto_Click;

        btnTestPusherDirection = new Button
        {
            Text = "推料開口專測",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 2, 8, 2),
            Enabled = false,
            BackColor = Color.FromArgb(234, 88, 12),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9.2F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnTestPusherDirection.FlatAppearance.BorderSize = 0;
        btnTestPusherDirection.Click += BtnTestPusherDirection_Click;
        toolTip.SetToolTip(btnTestPusherDirection, "僅推料缸伸出並高速連續讀取 X10 脈衝次數，判別開口朝左/朝右後自動退回。");

        var sourceFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Margin = new Padding(0)
        };

        rdoHardwarePanel = new RadioButton
        {
            Text = "實體面板 (X13~X17)",
            AutoSize = true,
            Margin = new Padding(0, 1, 0, 1),
            Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Regular)
        };
        rdoHardwarePanel.CheckedChanged += PanelSource_CheckedChanged;

        rdoSoftwarePanel = new RadioButton
        {
            Text = "軟體面板 (下方操作)",
            AutoSize = true,
            Checked = true,
            Margin = new Padding(0, 1, 0, 0),
            Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Bold),
            ForeColor = Color.FromArgb(37, 99, 235)
        };
        rdoSoftwarePanel.CheckedChanged += PanelSource_CheckedChanged;

        sourceFlow.Controls.AddRange([rdoHardwarePanel, rdoSoftwarePanel]);

        lblAutoHint = new Label
        {
            Text = "※ 啟動自動控制後，手動 I/O 按鈕將暫時鎖定；「推料開口專測」可單獨高速測試 X10 方向判別。",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Microsoft JhengHei UI", 8F, FontStyle.Regular),
            ForeColor = Color.FromArgb(100, 116, 139)
        };

        autoCtrlGrid.Controls.Add(btnToggleAuto, 0, 0);
        autoCtrlGrid.Controls.Add(btnTestPusherDirection, 1, 0);
        autoCtrlGrid.Controls.Add(sourceFlow, 2, 0);
        autoCtrlGrid.Controls.Add(lblAutoHint, 0, 1);
        autoCtrlGrid.SetColumnSpan(lblAutoHint, 3);
        grpAutoControl.Controls.Add(autoCtrlGrid);

        // ===== 左下：軟體控制面板 + 三色燈 =====
        grpSoftPanel = new GroupBox
        {
            Text = "控制面板 (COS1 / COS2 / ST-RST / EMS / 三色燈)",
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
            Padding = new Padding(8, 4, 8, 6),
            BackColor = Color.White,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };

        var panelGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3
        };
        panelGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48F));
        panelGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52F));
        panelGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 44F));
        panelGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 26F));
        panelGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 30F));

        grpCos1 = new GroupBox
        {
            Text = "COS1 模式 (X13)",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 4, 4),
            Padding = new Padding(6, 2, 4, 2),
            Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Bold)
        };

        var cos1Flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        rdoCos1Homing = new RadioButton { Text = "復歸模式 (左切/OFF)", AutoSize = true, Checked = true, Font = new Font("Microsoft JhengHei UI", 8.5F) };
        rdoCos1Work = new RadioButton { Text = "工作模式 (右切/ON)", AutoSize = true, Font = new Font("Microsoft JhengHei UI", 8.5F) };
        cos1Flow.Controls.AddRange([rdoCos1Homing, rdoCos1Work]);
        grpCos1.Controls.Add(cos1Flow);

        grpCos2 = new GroupBox
        {
            Text = "COS2 功能 (X14 / X15)",
            Dock = DockStyle.Fill,
            Margin = new Padding(4, 0, 0, 4),
            Padding = new Padding(6, 2, 4, 2),
            Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Bold)
        };

        var cos2Flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        rdoCos2Single = new RadioButton { Text = "單一循環 (中段)", AutoSize = true, Checked = true, Font = new Font("Microsoft JhengHei UI", 8.5F) };
        rdoCos2Continuous = new RadioButton { Text = "連續循環 4件 (X15)", AutoSize = true, Font = new Font("Microsoft JhengHei UI", 8.5F) };
        rdoCos2Tuning = new RadioButton { Text = "指定/調機 # (X14)", AutoSize = true, Font = new Font("Microsoft JhengHei UI", 8.5F) };
        cos2Flow.Controls.AddRange([rdoCos2Single, rdoCos2Continuous, rdoCos2Tuning]);
        grpCos2.Controls.Add(cos2Flow);

        btnSoftStartReset = new Button
        {
            Text = "ST / RST (啟動/復歸/步進)",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 2, 4, 4),
            BackColor = Color.FromArgb(37, 99, 235),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnSoftStartReset.FlatAppearance.BorderSize = 0;
        btnSoftStartReset.Click += BtnSoftStartReset_Click;

        chkSoftEms = new CheckBox
        {
            Appearance = Appearance.Button,
            Text = "EMS 緊急停止 (正常)",
            TextAlign = ContentAlignment.MiddleCenter,
            Dock = DockStyle.Fill,
            Margin = new Padding(4, 2, 0, 4),
            BackColor = Color.FromArgb(254, 226, 226),
            ForeColor = Color.FromArgb(185, 28, 28),
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        chkSoftEms.FlatAppearance.BorderColor = Color.FromArgb(220, 38, 38);
        chkSoftEms.CheckedChanged += ChkSoftEms_CheckedChanged;

        var lampsRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Margin = new Padding(0)
        };
        lampsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
        lampsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
        lampsRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34F));
        lampsRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        lampPanelRL = new IndicatorLamp { LabelText = "RL 紅燈(Y15)", OnColor = Color.FromArgb(220, 38, 38), Dock = DockStyle.Fill, Font = new Font("Microsoft JhengHei UI", 8.2F, FontStyle.Bold) };
        lampPanelYL = new IndicatorLamp { LabelText = "YL 黃燈(Y16)", OnColor = Color.FromArgb(234, 179, 8), Dock = DockStyle.Fill, Font = new Font("Microsoft JhengHei UI", 8.2F, FontStyle.Bold) };
        lampPanelGL = new IndicatorLamp { LabelText = "GL 綠燈(Y17)", OnColor = Color.FromArgb(22, 163, 74), Dock = DockStyle.Fill, Font = new Font("Microsoft JhengHei UI", 8.2F, FontStyle.Bold) };

        lampsRow.Controls.Add(lampPanelRL, 0, 0);
        lampsRow.Controls.Add(lampPanelYL, 1, 0);
        lampsRow.Controls.Add(lampPanelGL, 2, 0);

        panelGrid.Controls.Add(grpCos1, 0, 0);
        panelGrid.Controls.Add(grpCos2, 1, 0);
        panelGrid.Controls.Add(btnSoftStartReset, 0, 1);
        panelGrid.Controls.Add(chkSoftEms, 1, 1);
        panelGrid.Controls.Add(lampsRow, 0, 2);
        panelGrid.SetColumnSpan(lampsRow, 2);
        grpSoftPanel.Controls.Add(panelGrid);

        leftStack.Controls.Add(grpAutoControl, 0, 0);
        leftStack.Controls.Add(grpSoftPanel, 0, 1);

        // ===== 右側：即時狀態看板與步序追蹤 =====
        grpAutoStatus = new GroupBox
        {
            Text = "狀態機即時監控與步序追蹤",
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
            Padding = new Padding(10, 6, 10, 8),
            BackColor = Color.White,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };

        var statusLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4
        };
        statusLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        statusLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        statusLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
        statusLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
        statusLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var stateRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0) };
        lblCurrentStateTitle = new Label
        {
            Text = "目前狀態：",
            AutoSize = true,
            Margin = new Padding(0, 4, 4, 0),
            ForeColor = Color.FromArgb(71, 85, 105)
        };
        lblCurrentStateValue = new Label
        {
            Text = "尚未啟動自動控制",
            AutoSize = true,
            Margin = new Padding(0, 2, 0, 0),
            Font = new Font("Microsoft JhengHei UI", 10.5F, FontStyle.Bold),
            ForeColor = Color.FromArgb(30, 64, 175)
        };
        stateRow.Controls.AddRange([lblCurrentStateTitle, lblCurrentStateValue]);

        lblStatusDetail = new Label
        {
            Text = "請先連線 PLC（或模擬器），再點擊「啟動自動控制」。",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 2, 0, 4),
            BackColor = Color.FromArgb(248, 250, 252),
            BorderStyle = BorderStyle.FixedSingle,
            Padding = new Padding(6, 4, 6, 4),
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Regular),
            ForeColor = Color.FromArgb(30, 41, 59)
        };

        var badgesRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Margin = new Padding(0, 0, 0, 4)
        };
        badgesRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
        badgesRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
        badgesRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34F));
        badgesRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        lblOriginBadge = new Label
        {
            Text = "機械原點：未確認",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 4, 0),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.FromArgb(226, 232, 240),
            ForeColor = Color.FromArgb(51, 65, 85),
            Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Bold)
        };

        lblCycleCounter = new Label
        {
            Text = "完成件數：0 / 1",
            Dock = DockStyle.Fill,
            Margin = new Padding(2, 0, 2, 0),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.FromArgb(239, 246, 255),
            ForeColor = Color.FromArgb(30, 64, 175),
            Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Bold)
        };

        lblDirectionInfo = new Label
        {
            Text = "料件方向：尚未判別",
            Dock = DockStyle.Fill,
            Margin = new Padding(4, 0, 0, 0),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.FromArgb(248, 250, 252),
            ForeColor = Color.FromArgb(51, 65, 85),
            Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Bold)
        };

        badgesRow.Controls.Add(lblOriginBadge, 0, 0);
        badgesRow.Controls.Add(lblCycleCounter, 1, 0);
        badgesRow.Controls.Add(lblDirectionInfo, 2, 0);

        lstWorkflowSteps = new ListBox
        {
            Dock = DockStyle.Fill,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular),
            IntegralHeight = false,
            SelectionMode = SelectionMode.One
        };
        lstWorkflowSteps.Items.AddRange(
        [
            "步序 1  [N] 系統初始／待機燈亮 (GL)／運轉燈滅 (RL)",
            "步序 2  [S] 推出工件 A (Y0)／s1 驅動計數器 k → a1(X0)",
            "步序 3  [S] 料件方向判別：k=2 凹槽在左(4) / k=1 凹槽在右(4')",
            "步序 4/4' 迴轉缸轉至 -90°(Y4/b2) 或 +90°(Y3/b1)",
            "步序 5  [S] 升降馬達 R1 下降 (Y7) → d1(X7) [# 調機暫停點 1]",
            "步序 6  [S] 真空吸盤吸 C+ (Y5) → ps1(X5)",
            "步序 7  [S] 推料缸後退 (Y0 OFF) → a0(X1)",
            "步序 8  [S] 升降馬達 R1 上升 (Y7) → d0(X6)",
            "步序 9  [S] 迴轉缸轉至 0° (Y3+Y4) → b0(X2)",
            "步序 10 [S] 升降馬達 R1 下降排料 (Y7) → d1(X7) [# 調機暫停點 2]",
            "步序 11 [S] 吸盤放 C- (Y6) → /PS1(X5=OFF)",
            "步序 12 [S] 升降馬達 R1 上升 (Y7) → d0(X6)",
            "步序 13 [S] 模式判別、清除記憶 (單一/調機/滿4件→1；未滿→2)"
        ]);

        statusLayout.Controls.Add(stateRow, 0, 0);
        statusLayout.Controls.Add(lblStatusDetail, 0, 1);
        statusLayout.Controls.Add(badgesRow, 0, 2);
        statusLayout.Controls.Add(lstWorkflowSteps, 0, 3);
        grpAutoStatus.Controls.Add(statusLayout);

        upperSplit.Controls.Add(leftStack, 0, 0);
        upperSplit.Controls.Add(grpAutoStatus, 1, 0);

        // ===== 下方：機構感測器即時狀態 (X0~X7, X10) =====
        grpAutoSensors = new GroupBox
        {
            Text = "機構感測器即時狀態 (X0~X7, X10) — 模擬器模式下可直接點擊切換測試流程",
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
            Padding = new Padding(6, 4, 6, 4),
            BackColor = Color.White,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };

        tblAutoSensors = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 9,
            RowCount = 1,
            BackColor = Color.White
        };

        for (int col = 0; col < 9; col++)
        {
            tblAutoSensors.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / 9F));
        }
        tblAutoSensors.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        for (int i = 0; i < 9; i++)
        {
            int xIndex = i;
            string label = Mech03IoMap.XDescriptions.TryGetValue(xIndex, out string? desc)
                ? desc
                : Plc.Fx3uProtocol.GetPointName('X', xIndex);

            var lamp = new IndicatorLamp
            {
                LabelText = label,
                Dock = DockStyle.Fill,
                Margin = new Padding(1),
                Font = new Font("Microsoft JhengHei UI", 7.8F, FontStyle.Bold),
                Tag = xIndex
            };
            lamp.Click += XLamp_Click;
            _autoSensorLamps[i] = lamp;
            tblAutoSensors.Controls.Add(lamp, i, 0);
        }

        grpAutoSensors.Controls.Add(tblAutoSensors);

        // ===== 最下方：本地端模型聯動 (完成出料動作自動送出訊息給 LLM) =====
        grpAutoLocalLlm = new GroupBox
        {
            Text = "本地端模型聯動（勾選後，完成出料動作會自動送出訊息給指定的 LLM）",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 6, 0, 0),
            Padding = new Padding(8, 4, 8, 4),
            BackColor = Color.White,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };

        var llmLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3
        };
        llmLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
        llmLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
        llmLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var llmCheckRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0)
        };

        chkAutoLlmOllama = new CheckBox
        {
            Text = "Ollama",
            AutoSize = true,
            Margin = new Padding(0, 4, 16, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        chkAutoLlmAnythingLlm = new CheckBox
        {
            Text = "AnythingLLM",
            AutoSize = true,
            Margin = new Padding(0, 4, 16, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        chkAutoLlmLmStudio = new CheckBox
        {
            Text = "LM Studio",
            AutoSize = true,
            Margin = new Padding(0, 4, 16, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        chkAutoLlmGemini = new CheckBox
        {
            Text = "Gemini",
            AutoSize = true,
            Margin = new Padding(0, 4, 20, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        lblAutoLlmStatus = new Label
        {
            Text = "狀態：未勾選啟用任何 LLM",
            AutoSize = true,
            Margin = new Padding(0, 5, 0, 0),
            ForeColor = Color.FromArgb(100, 116, 139),
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Regular)
        };
        llmCheckRow.Controls.AddRange([chkAutoLlmOllama, chkAutoLlmAnythingLlm, chkAutoLlmLmStudio, chkAutoLlmGemini, lblAutoLlmStatus]);

        var llmMsgRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            Margin = new Padding(0)
        };
        llmMsgRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 102F));
        llmMsgRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        llmMsgRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96F));
        llmMsgRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96F));
        llmMsgRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96F));

        var lblAutoLlmMsg = new Label
        {
            Text = "出料送出訊息：",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        txtAutoLlmMessage = new TextBox
        {
            Text = "完成一個工件",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 4, 8, 4),
            Font = new Font("Microsoft JhengHei UI", 9.2F, FontStyle.Regular)
        };
        btnAutoLlmTestSend = new Button
        {
            Text = "測試送出",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 3, 6, 3),
            BackColor = Color.FromArgb(37, 99, 235),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnAutoLlmTestSend.FlatAppearance.BorderSize = 0;
        btnAutoLlmTestSend.Click += BtnAutoLlmTestSend_Click;

        btnAutoLlmShowReply = new Button
        {
            Text = "查看回覆",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 3, 6, 3),
            BackColor = Color.FromArgb(100, 116, 139),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnAutoLlmShowReply.FlatAppearance.BorderSize = 0;
        btnAutoLlmShowReply.Click += BtnAutoLlmShowReply_Click;

        btnAutoLlmClearReply = new Button
        {
            Text = "清空回覆",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 3, 0, 3),
            BackColor = Color.FromArgb(220, 38, 38),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnAutoLlmClearReply.FlatAppearance.BorderSize = 0;
        btnAutoLlmClearReply.Click += (_, _) =>
        {
            txtAutoLlmReply.Clear();
            _autoLlmReplyHistory.Clear();
            lblAutoLlmStatus.Text = "狀態：已清空回覆訊息";
            lblAutoLlmStatus.ForeColor = Color.FromArgb(100, 116, 139);
        };

        llmMsgRow.Controls.Add(lblAutoLlmMsg, 0, 0);
        llmMsgRow.Controls.Add(txtAutoLlmMessage, 1, 0);
        llmMsgRow.Controls.Add(btnAutoLlmTestSend, 2, 0);
        llmMsgRow.Controls.Add(btnAutoLlmShowReply, 3, 0);
        llmMsgRow.Controls.Add(btnAutoLlmClearReply, 4, 0);

        var llmReplyRow = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 2, 0, 0)
        };
        llmReplyRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 102F));
        llmReplyRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        var lblAutoLlmReply = new Label
        {
            Text = "LLM 回覆訊息：",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.TopLeft,
            Padding = new Padding(0, 6, 0, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        txtAutoLlmReply = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Margin = new Padding(0, 2, 0, 2),
            BackColor = Color.FromArgb(248, 250, 252),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        llmReplyRow.Controls.Add(lblAutoLlmReply, 0, 0);
        llmReplyRow.Controls.Add(txtAutoLlmReply, 1, 0);

        llmLayout.Controls.Add(llmCheckRow, 0, 0);
        llmLayout.Controls.Add(llmMsgRow, 0, 1);
        llmLayout.Controls.Add(llmReplyRow, 0, 2);
        grpAutoLocalLlm.Controls.Add(llmLayout);

        autoRoot.Controls.Add(upperSplit, 0, 0);
        autoRoot.Controls.Add(grpAutoSensors, 0, 1);
        autoRoot.Controls.Add(grpAutoLocalLlm, 0, 2);
        tabAuto.Controls.Add(autoRoot);
    }

    private void BuildVisionTab()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = Color.FromArgb(241, 245, 249)
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 210F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        // 左上：Google Teachable Machine 啟動與規則說明
        var grpLaunch = new GroupBox
        {
            Text = "Google Teachable Machine 視覺辨識控制",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(12),
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold)
        };

        lblVisionModelUrl = new Label
        {
            Text = "模型網址：https://teachablemachine.withgoogle.com/models/ggur8OhP8/\n" +
                   "判別規則：Yellow → 亮黃燈 (Y16) + 黃色工件入料｜Silver → 亮紅燈 (Y15) + 銀色工件入料｜NULL → 不亮燈",
            Dock = DockStyle.Top,
            Height = 52,
            ForeColor = Color.FromArgb(51, 65, 85),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };

        var launchBtnFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 54,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 8, 0, 0)
        };

        btnVisionOpenBrowser = new Button
        {
            Text = "📷 開啟視覺鏡頭辨識畫面 (獨立頁)",
            Size = new Size(250, 38),
            Margin = new Padding(0, 0, 12, 0),
            BackColor = Color.FromArgb(217, 119, 6),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnVisionOpenBrowser.FlatAppearance.BorderSize = 0;
        btnVisionOpenBrowser.Click += BtnOpenVision_Click;

        btnVisionOpen3D = new Button
        {
            Text = "🧊 開啟 3D 數位孿生 (含入料槽同步)",
            Size = new Size(240, 38),
            BackColor = Color.FromArgb(14, 116, 144),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnVisionOpen3D.FlatAppearance.BorderSize = 0;
        btnVisionOpen3D.Click += BtnOpenDigitalTwin_Click;

        launchBtnFlow.Controls.AddRange([btnVisionOpenBrowser, btnVisionOpen3D]);

        var lblTip = new Label
        {
            Text = "提示：同時開啟「視覺鏡頭辨識畫面」與「3D 數位孿生」即可即時虛實同動——攝影機辨識結果會同步驅動實體/模擬 PLC 燈號並將工件投入 3D 入料槽。",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(100, 116, 139),
            Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Regular)
        };

        grpLaunch.Controls.Add(lblTip);
        grpLaunch.Controls.Add(launchBtnFlow);
        grpLaunch.Controls.Add(lblVisionModelUrl);

        // 右上：即時辨識狀態
        var grpStatus = new GroupBox
        {
            Text = "即時視覺辨識狀態",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(12),
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold)
        };

        var statusStack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4
        };
        for (int r = 0; r < 4; r++)
        {
            statusStack.RowStyles.Add(new RowStyle(SizeType.Percent, 25F));
        }

        lblVisionControlState = new Label
        {
            Text = "視覺燈號控制：未啟用（由 PLC / SFC 控制）",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Color.FromArgb(100, 116, 139),
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold)
        };

        lblVisionCurrentLabel = new Label
        {
            Text = "目前辨識結果：NULL",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Color.FromArgb(15, 23, 42),
            Font = new Font("Microsoft JhengHei UI", 12F, FontStyle.Bold)
        };

        lblVisionConfidence = new Label
        {
            Text = "辨識信心度：0%",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Color.FromArgb(51, 65, 85),
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Regular)
        };

        lblVisionFeedCount = new Label
        {
            Text = "視覺累計入料件數：0 件",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Color.FromArgb(37, 99, 235),
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold)
        };

        statusStack.Controls.Add(lblVisionControlState, 0, 0);
        statusStack.Controls.Add(lblVisionCurrentLabel, 0, 1);
        statusStack.Controls.Add(lblVisionConfidence, 0, 2);
        statusStack.Controls.Add(lblVisionFeedCount, 0, 3);
        grpStatus.Controls.Add(statusStack);

        // 左下：快速測試控制（免鏡頭直接測試 PLC 燈號與入料槽）
        var grpSim = new GroupBox
        {
            Text = "快速測試控制（直接驅動實體/模擬 PLC 燈號與 3D 入料槽）",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(12),
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold)
        };

        var simBtnFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Padding = new Padding(4, 12, 4, 4)
        };

        btnVisionSimYellow = new Button
        {
            Text = "🟡 模擬 Yellow (亮黃燈 Y16 + 黃色入料)",
            Size = new Size(255, 42),
            Margin = new Padding(0, 0, 10, 10),
            BackColor = Color.FromArgb(202, 138, 4),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnVisionSimYellow.FlatAppearance.BorderSize = 0;
        btnVisionSimYellow.Click += (_, _) => TriggerLocalVisionTest("Yellow");

        btnVisionSimSilver = new Button
        {
            Text = "🔴 模擬 Silver (亮紅燈 Y15 + 銀色入料)",
            Size = new Size(255, 42),
            Margin = new Padding(0, 0, 10, 10),
            BackColor = Color.FromArgb(220, 38, 38),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnVisionSimSilver.FlatAppearance.BorderSize = 0;
        btnVisionSimSilver.Click += (_, _) => TriggerLocalVisionTest("Silver");

        btnVisionSimNull = new Button
        {
            Text = "⚫ 模擬 NULL (不亮燈)",
            Size = new Size(190, 42),
            Margin = new Padding(0, 0, 10, 10),
            BackColor = Color.FromArgb(71, 85, 105),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnVisionSimNull.FlatAppearance.BorderSize = 0;
        btnVisionSimNull.Click += (_, _) => TriggerLocalVisionTest("NULL");

        btnVisionReleaseControl = new Button
        {
            Text = "釋放視覺燈號控制",
            Size = new Size(170, 42),
            Margin = new Padding(0, 0, 10, 10),
            BackColor = Color.FromArgb(226, 232, 240),
            ForeColor = Color.FromArgb(15, 23, 42),
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnVisionReleaseControl.FlatAppearance.BorderSize = 0;
        btnVisionReleaseControl.Click += (_, _) => ReleaseLocalVisionControl();

        simBtnFlow.Controls.AddRange([btnVisionSimYellow, btnVisionSimSilver, btnVisionSimNull, btnVisionReleaseControl]);
        grpSim.Controls.Add(simBtnFlow);

        // 右下：三色警示燈同步監視
        var grpLamps = new GroupBox
        {
            Text = "PLC 三色警示燈即時輸出 (Y15 / Y16 / Y17)",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(12),
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold)
        };

        var lampGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1
        };
        lampGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
        lampGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
        lampGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34F));
        lampGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        lampVisionRed = new IndicatorLamp
        {
            LabelText = "Y15 紅燈 (Silver)",
            OnColor = Color.FromArgb(239, 68, 68),
            Dock = DockStyle.Fill
        };
        lampVisionYellow = new IndicatorLamp
        {
            LabelText = "Y16 黃燈 (Yellow)",
            OnColor = Color.FromArgb(245, 158, 11),
            Dock = DockStyle.Fill
        };
        lampVisionGreen = new IndicatorLamp
        {
            LabelText = "Y17 綠燈 (待機)",
            OnColor = Color.FromArgb(34, 197, 94),
            Dock = DockStyle.Fill
        };

        lampGrid.Controls.Add(lampVisionRed, 0, 0);
        lampGrid.Controls.Add(lampVisionYellow, 1, 0);
        lampGrid.Controls.Add(lampVisionGreen, 2, 0);
        grpLamps.Controls.Add(lampGrid);

        root.Controls.Add(grpLaunch, 0, 0);
        root.Controls.Add(grpStatus, 1, 0);
        root.Controls.Add(grpSim, 0, 1);
        root.Controls.Add(grpLamps, 1, 1);
        tabVision.Controls.Add(root);
    }

    private void BuildWebServerTab()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.FromArgb(241, 245, 249)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 165F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        // 上方：伺服器設定與啟停控制
        var grpConfig = new GroupBox
        {
            Text = "內建 Web Server 設定（支援 HTTPS / WSS 與區域網路連線）",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(12),
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold)
        };

        var row1 = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 38,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 4, 0, 0)
        };

        var lblHttpPort = new Label
        {
            Text = "HTTP 埠號：",
            AutoSize = true,
            Margin = new Padding(0, 5, 4, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };

        nudWebHttpPort = new NumericUpDown
        {
            Width = 76,
            Minimum = 1,
            Maximum = 65535,
            Value = DigitalTwin.DigitalTwinServer.DefaultPort,
            Margin = new Padding(0, 2, 16, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };

        chkWebEnableHttps = new CheckBox
        {
            Text = "啟用 HTTPS (自動產生自簽憑證)",
            AutoSize = true,
            Checked = true,
            Margin = new Padding(0, 4, 8, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 118, 110)
        };
        chkWebEnableHttps.CheckedChanged += (_, _) => nudWebHttpsPort.Enabled = chkWebEnableHttps.Checked;

        var lblHttpsPort = new Label
        {
            Text = "HTTPS 埠號：",
            AutoSize = true,
            Margin = new Padding(4, 5, 4, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };

        nudWebHttpsPort = new NumericUpDown
        {
            Width = 76,
            Minimum = 1,
            Maximum = 65535,
            Value = DigitalTwin.DigitalTwinServer.DefaultHttpsPort,
            Margin = new Padding(0, 2, 16, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };

        chkWebListenLan = new CheckBox
        {
            Text = "允許區域網路連線 (0.0.0.0)",
            AutoSize = true,
            Checked = true,
            Margin = new Padding(0, 4, 0, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            ForeColor = Color.FromArgb(37, 99, 235)
        };

        row1.Controls.AddRange([lblHttpPort, nudWebHttpPort, chkWebEnableHttps, lblHttpsPort, nudWebHttpsPort, chkWebListenLan]);

        var row2 = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 46,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 6, 0, 0)
        };

        btnWebServerToggle = new Button
        {
            Text = "▶ 啟動 Web Server (HTTPS)",
            Size = new Size(210, 34),
            Margin = new Padding(0, 0, 14, 0),
            BackColor = Color.FromArgb(22, 163, 74),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnWebServerToggle.FlatAppearance.BorderSize = 0;
        btnWebServerToggle.Click += BtnWebServerToggle_Click;

        lblWebServerStatus = new Label
        {
            Text = "狀態：尚未啟動",
            AutoSize = true,
            Margin = new Padding(0, 8, 0, 0),
            ForeColor = Color.FromArgb(100, 116, 139),
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold)
        };

        row2.Controls.AddRange([btnWebServerToggle, lblWebServerStatus]);

        var lblHint = new Label
        {
            Text = "說明：手機或區網電腦透過 HTTPS 開啟視覺頁即可使用攝影機（首次連線若出現自簽憑證警告，請點「進階 → 繼續前往」；若無法連線請允許 Windows 防火牆）。",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(100, 116, 139),
            Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Regular)
        };

        grpConfig.Controls.Add(lblHint);
        grpConfig.Controls.Add(row2);
        grpConfig.Controls.Add(row1);

        // 下方：可用連線網址清單
        var grpUrls = new GroupBox
        {
            Text = "可用網路連線網址（雙擊或點按鈕開啟／複製）",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(12),
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold)
        };

        var urlActionFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 42,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 6, 0, 0)
        };

        btnWebOpenSelectedUrl = new Button
        {
            Text = "🌐 以瀏覽器開啟所選網址",
            Size = new Size(190, 32),
            Margin = new Padding(0, 0, 10, 0),
            BackColor = Color.FromArgb(14, 116, 144),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnWebOpenSelectedUrl.FlatAppearance.BorderSize = 0;
        btnWebOpenSelectedUrl.Click += BtnWebOpenSelectedUrl_Click;

        btnWebCopySelectedUrl = new Button
        {
            Text = "📋 複製所選網址",
            Size = new Size(140, 32),
            BackColor = Color.FromArgb(51, 65, 85),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnWebCopySelectedUrl.FlatAppearance.BorderSize = 0;
        btnWebCopySelectedUrl.Click += BtnWebCopySelectedUrl_Click;

        urlActionFlow.Controls.AddRange([btnWebOpenSelectedUrl, btnWebCopySelectedUrl]);

        lstWebServerUrls = new ListBox
        {
            Dock = DockStyle.Fill,
            Font = new Font("Consolas", 10.5F, FontStyle.Regular),
            IntegralHeight = false
        };
        lstWebServerUrls.DoubleClick += BtnWebOpenSelectedUrl_Click;

        grpUrls.Controls.Add(lstWebServerUrls);
        grpUrls.Controls.Add(urlActionFlow);

        root.Controls.Add(grpConfig, 0, 0);
        root.Controls.Add(grpUrls, 0, 1);
        tabWebServer.Controls.Add(root);
    }

    private void BuildEpsonTab()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.FromArgb(241, 245, 249)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 128F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 152F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        // 上方：Epson RC+ 7.0 TCP/IP 連線列
        var grpConn = new GroupBox
        {
            Text = "Epson RC+ 7.0 (MechatronicsC3_C4) TCP/IP 連線設定",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(10, 6, 10, 6),
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Bold)
        };

        var connFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 36,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 2, 0, 0)
        };

        var lblHost = new Label { Text = "IP 位址：", AutoSize = true, Margin = new Padding(0, 6, 4, 0), Font = new Font("Microsoft JhengHei UI", 9F) };
        txtEpsonHost = new TextBox { Text = "127.0.0.1", Width = 118, Margin = new Padding(0, 3, 12, 0), Font = new Font("Consolas", 9.5F) };

        var lblPort = new Label { Text = "Port：", AutoSize = true, Margin = new Padding(0, 6, 4, 0), Font = new Font("Microsoft JhengHei UI", 9F) };
        nudEpsonPort = new NumericUpDown { Minimum = 1, Maximum = 65535, Value = 2001, Width = 74, Margin = new Padding(0, 3, 14, 0), Font = new Font("Microsoft JhengHei UI", 9F) };

        btnEpsonConnect = new Button
        {
            Text = "連線 Epson RC+ 7.0",
            Size = new Size(165, 28),
            Margin = new Padding(0, 0, 14, 0),
            BackColor = Color.FromArgb(37, 99, 235),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnEpsonConnect.FlatAppearance.BorderSize = 0;
        btnEpsonConnect.Click += BtnEpsonConnect_Click;

        lblEpsonStatus = new Label
        {
            Text = "狀態：尚未連線（請於 RC+ 7.0 執行 main）",
            AutoSize = true,
            Margin = new Padding(0, 6, 0, 0),
            ForeColor = Color.FromArgb(100, 116, 139),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };

        connFlow.Controls.AddRange([lblHost, txtEpsonHost, lblPort, nudEpsonPort, btnEpsonConnect, lblEpsonStatus]);

        chkEpsonAutoContinue = new CheckBox
        {
            Text = "當 Epson C4 將工件放入入料倉後，自動同步至 3D 入料槽並觸發 C# / 數位孿生繼續動作",
            Dock = DockStyle.Top,
            Height = 26,
            Checked = true,
            ForeColor = Color.FromArgb(21, 128, 61),
            Font = new Font("Microsoft JhengHei UI", 9.2F, FontStyle.Bold)
        };

        lblEpsonLastFed = new Label
        {
            Text = "專案位置：C:\\EpsonRC70\\projects\\MechatronicsC3_C4\\MechatronicsC3_C4.sprj｜最近入料：尚未入料",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(71, 85, 105),
            Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Regular)
        };

        grpConn.Controls.Add(lblEpsonLastFed);
        grpConn.Controls.Add(chkEpsonAutoContinue);
        grpConn.Controls.Add(connFlow);

        // 中段：C4 機械手臂抓取入料指令與離線模擬驗證
        var grpCmd = new GroupBox
        {
            Text = "C4 手臂抓取工件放入機丙第三題入料倉（內建雙視覺三變異檢測：來料變異 → 向上相機吸偏量測 → 入料倉補償）",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(10, 4, 10, 4),
            Font = new Font("Microsoft JhengHei UI", 9.2F, FontStyle.Bold)
        };

        var cmdFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 86,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Padding = new Padding(0, 4, 0, 0)
        };

        Button MakeEpsonBtn(string text, Color bg, string cmd, int width = 225, int height = 36)
        {
            var b = new Button
            {
                Text = text,
                Size = new Size(width, height),
                Margin = new Padding(0, 0, 8, 6),
                BackColor = bg,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Enabled = false
            };
            b.FlatAppearance.BorderSize = 0;
            b.Click += async (_, _) => await SendEpsonCommandAsync(cmd);
            return b;
        }

        btnEpsonYellowLeft = MakeEpsonBtn("🟡 抓取 黃色塑膠 (凹槽朝左)", Color.FromArgb(202, 138, 4), "YELLOW_LEFT");
        btnEpsonYellowRight = MakeEpsonBtn("🟡 抓取 黃色塑膠 (凹槽朝右)", Color.FromArgb(180, 83, 9), "YELLOW_RIGHT");
        btnEpsonSilverLeft = MakeEpsonBtn("⚪ 抓取 銀色金屬 (凹槽朝左)", Color.FromArgb(71, 85, 105), "SILVER_LEFT");
        btnEpsonSilverRight = MakeEpsonBtn("⚪ 抓取 銀色金屬 (凹槽朝右)", Color.FromArgb(51, 65, 85), "SILVER_RIGHT");
        btnEpsonFeedAll = MakeEpsonBtn("📦 連續抓取 4 件投入 (ALL)", Color.FromArgb(14, 116, 144), "ALL");
        btnEpsonHome = MakeEpsonBtn("🏠 C4 手臂回待機點 (HOME)", Color.FromArgb(30, 41, 59), "HOME");

        cmdFlow.Controls.AddRange([
            btnEpsonYellowLeft, btnEpsonYellowRight,
            btnEpsonSilverLeft, btnEpsonSilverRight,
            btnEpsonFeedAll, btnEpsonHome
        ]);

        var simRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            Padding = new Padding(0, 4, 0, 0)
        };

        var lblSimTitle = new Label
        {
            Text = "離線模擬驗證：",
            AutoSize = true,
            Margin = new Padding(0, 6, 8, 0),
            ForeColor = Color.FromArgb(100, 116, 139),
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Regular)
        };

        var btnSimYellow = new Button
        {
            Text = "模擬投入：黃色塑膠(朝左) + 續動",
            Size = new Size(215, 28),
            Margin = new Padding(0, 0, 8, 0),
            BackColor = Color.FromArgb(217, 119, 6),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnSimYellow.FlatAppearance.BorderSize = 0;
        btnSimYellow.Click += (_, _) => HandleEpsonWorkpieceFed("plastic", "left", "SIM_YELLOW_LEFT");

        var btnSimSilver = new Button
        {
            Text = "模擬投入：銀色金屬(朝右) + 續動",
            Size = new Size(215, 28),
            BackColor = Color.FromArgb(71, 85, 105),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 8.5F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnSimSilver.FlatAppearance.BorderSize = 0;
        btnSimSilver.Click += (_, _) => HandleEpsonWorkpieceFed("metal", "right", "SIM_SILVER_RIGHT");

        simRow.Controls.AddRange([lblSimTitle, btnSimYellow, btnSimSilver]);

        grpCmd.Controls.Add(simRow);
        grpCmd.Controls.Add(cmdFlow);

        // 下方：雙視覺補償控制與同組三變異 A/B 精度對比看板
        var grpVision = new GroupBox
        {
            Text = "雙視覺補償開關與同組三變異 A/B 精度對比看板（PASS 標準：距離 ≤ 0.50 mm 且 角度 ≤ 0.50°）",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(10, 6, 10, 6),
            Font = new Font("Microsoft JhengHei UI", 9.2F, FontStyle.Bold)
        };

        var visToolbar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 40,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 2, 0, 0)
        };

        btnEpsonVisOn = MakeEpsonBtn("🟢 上視覺補償 ON", Color.FromArgb(22, 163, 74), "VIS_ON", width: 155, height: 32);
        btnEpsonVisOff = MakeEpsonBtn("🔴 上視覺補償 OFF", Color.FromArgb(220, 38, 38), "VIS_OFF", width: 155, height: 32);
        btnEpsonVisCompare = MakeEpsonBtn("⚖️ 同組三變異 A/B 精度對比", Color.FromArgb(124, 58, 237), "VIS_COMPARE", width: 225, height: 32);

        btnEpsonVisClear = new Button
        {
            Text = "🧹 清除紀錄",
            Size = new Size(105, 32),
            Margin = new Padding(0, 0, 12, 0),
            BackColor = Color.FromArgb(100, 116, 139),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnEpsonVisClear.FlatAppearance.BorderSize = 0;
        btnEpsonVisClear.Click += (_, _) => lvwEpsonVisionResults.Items.Clear();

        lblEpsonTopVisionBadge = new Label
        {
            Text = "上視覺補償：ON（雙相機全補償）",
            AutoSize = true,
            Margin = new Padding(4, 7, 0, 0),
            ForeColor = Color.FromArgb(21, 128, 61),
            Font = new Font("Microsoft JhengHei UI", 9.2F, FontStyle.Bold)
        };

        visToolbar.Controls.AddRange([
            btnEpsonVisOn, btnEpsonVisOff, btnEpsonVisCompare, btnEpsonVisClear, lblEpsonTopVisionBadge
        ]);

        lvwEpsonVisionResults = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            Font = new Font("Consolas", 9F, FontStyle.Regular)
        };
        lvwEpsonVisionResults.Columns.Add("時間", 78);
        lvwEpsonVisionResults.Columns.Add("上視覺模式", 108);
        lvwEpsonVisionResults.Columns.Add("工件", 112);
        lvwEpsonVisionResults.Columns.Add("1.來料變異 (X,Y,U)", 155);
        lvwEpsonVisionResults.Columns.Add("2.吸嘴吸偏 (X,Y,U)", 155);
        lvwEpsonVisionResults.Columns.Add("3.目標變異 (X,Y,U)", 155);
        lvwEpsonVisionResults.Columns.Add("最終誤差 (Dist / dU)", 155);
        lvwEpsonVisionResults.Columns.Add("判定", 64);

        grpVision.Controls.Add(lvwEpsonVisionResults);
        grpVision.Controls.Add(visToolbar);

        root.Controls.Add(grpConn, 0, 0);
        root.Controls.Add(grpCmd, 0, 1);
        root.Controls.Add(grpVision, 0, 2);
        tabEpson.Controls.Add(root);
    }

    private void BuildOllamaTab()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.FromArgb(241, 245, 249)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 118F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        // 1. 連線與請求設定
        var grpRequest = new GroupBox
        {
            Text = "Ollama RESTful API 請求設定（支援 GET / POST / PUT / DELETE）",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(10, 6, 10, 6),
            Font = new Font("Microsoft JhengHei UI", 9.2F, FontStyle.Bold)
        };

        var reqLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        reqLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
        reqLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));

        var row1 = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0)
        };

        var lblUrl = new Label
        {
            Text = "Ollama Base URL：",
            AutoSize = true,
            Margin = new Padding(0, 7, 4, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        txtOllamaBaseUrl = new TextBox
        {
            Text = Fx3uMonitor.Ollama.OllamaApiDefaults.DefaultBaseUrl,
            Width = 230,
            Margin = new Padding(0, 4, 14, 0),
            Font = new Font("Consolas", 9.5F, FontStyle.Regular)
        };

        var lblModel = new Label
        {
            Text = "預設模型：",
            AutoSize = true,
            Margin = new Padding(0, 7, 4, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        cboOllamaModel = new ComboBox
        {
            Width = 210,
            Margin = new Padding(0, 4, 14, 0),
            DropDownStyle = ComboBoxStyle.DropDown,
            Font = new Font("Consolas", 9.2F, FontStyle.Regular)
        };
        foreach (string model in Fx3uMonitor.Ollama.OllamaApiDefaults.SupportedModels)
        {
            cboOllamaModel.Items.Add(model);
        }
        cboOllamaModel.Text = Fx3uMonitor.Ollama.OllamaApiDefaults.DefaultModel;

        lblOllamaStatus = new Label
        {
            Text = "狀態：待命中",
            AutoSize = true,
            Margin = new Padding(4, 7, 0, 0),
            ForeColor = Color.FromArgb(100, 116, 139),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };

        row1.Controls.AddRange([lblUrl, txtOllamaBaseUrl, lblModel, cboOllamaModel, lblOllamaStatus]);

        var row2 = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0)
        };

        var lblMethod = new Label
        {
            Text = "HTTP 方法：",
            AutoSize = true,
            Margin = new Padding(0, 8, 4, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        cboOllamaMethod = new ComboBox
        {
            Width = 90,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Margin = new Padding(0, 5, 12, 0),
            Font = new Font("Consolas", 9.5F, FontStyle.Bold)
        };
        cboOllamaMethod.Items.AddRange(["GET", "POST", "PUT", "DELETE"]);
        cboOllamaMethod.SelectedIndex = 0;

        var lblEndpoint = new Label
        {
            Text = "Endpoint：",
            AutoSize = true,
            Margin = new Padding(0, 8, 4, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        cboOllamaEndpoint = new ComboBox
        {
            Width = 220,
            DropDownStyle = ComboBoxStyle.DropDown,
            Margin = new Padding(0, 5, 14, 0),
            Font = new Font("Consolas", 9.5F, FontStyle.Regular)
        };
        cboOllamaEndpoint.Items.AddRange([
            Fx3uMonitor.Ollama.OllamaApiDefaults.TagsEndpoint,
            Fx3uMonitor.Ollama.OllamaApiDefaults.GenerateEndpoint,
            Fx3uMonitor.Ollama.OllamaApiDefaults.ChatEndpoint
        ]);
        cboOllamaEndpoint.Text = Fx3uMonitor.Ollama.OllamaApiDefaults.TagsEndpoint;

        btnOllamaSend = new Button
        {
            Text = "送出請求",
            Size = new Size(120, 31),
            Margin = new Padding(0, 2, 8, 0),
            BackColor = Color.FromArgb(37, 99, 235),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnOllamaSend.FlatAppearance.BorderSize = 0;
        btnOllamaSend.Click += BtnOllamaSend_Click;

        btnOllamaClear = new Button
        {
            Text = "清除結果",
            Size = new Size(100, 31),
            Margin = new Padding(0, 2, 0, 0),
            BackColor = Color.FromArgb(100, 116, 139),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnOllamaClear.FlatAppearance.BorderSize = 0;
        btnOllamaClear.Click += (_, _) =>
        {
            txtOllamaSummary.Clear();
            txtOllamaResponseRaw.Clear();
            lblOllamaStatus.Text = "狀態：已清除";
            lblOllamaStatus.ForeColor = Color.FromArgb(100, 116, 139);
        };

        row2.Controls.AddRange([lblMethod, cboOllamaMethod, lblEndpoint, cboOllamaEndpoint, btnOllamaSend, btnOllamaClear]);

        reqLayout.Controls.Add(row1, 0, 0);
        reqLayout.Controls.Add(row2, 0, 1);
        grpRequest.Controls.Add(reqLayout);

        // 2. 快捷範本工具列
        var presetFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(2, 6, 2, 0)
        };

        var lblPreset = new Label
        {
            Text = "快捷範例：",
            AutoSize = true,
            Margin = new Padding(0, 8, 8, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            ForeColor = Color.FromArgb(51, 65, 85)
        };

        btnOllamaPresetTags = new Button
        {
            Text = "GET /api/tags（模型清單）",
            Size = new Size(205, 32),
            Margin = new Padding(0, 0, 8, 0),
            BackColor = Color.FromArgb(16, 185, 129),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnOllamaPresetTags.FlatAppearance.BorderSize = 0;
        btnOllamaPresetTags.Click += BtnOllamaPresetTags_Click;

        btnOllamaPresetGenerate = new Button
        {
            Text = "POST /api/generate（五股簡介）",
            Size = new Size(225, 32),
            Margin = new Padding(0, 0, 8, 0),
            BackColor = Color.FromArgb(234, 88, 12),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnOllamaPresetGenerate.FlatAppearance.BorderSize = 0;
        btnOllamaPresetGenerate.Click += BtnOllamaPresetGenerate_Click;

        btnOllamaPresetChat = new Button
        {
            Text = "POST /api/chat（對話範例）",
            Size = new Size(205, 32),
            Margin = new Padding(0, 0, 8, 0),
            BackColor = Color.FromArgb(124, 58, 237),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnOllamaPresetChat.FlatAppearance.BorderSize = 0;
        btnOllamaPresetChat.Click += BtnOllamaPresetChat_Click;

        presetFlow.Controls.AddRange([lblPreset, btnOllamaPresetTags, btnOllamaPresetGenerate, btnOllamaPresetChat]);

        // 3. 左右分割：左為 Request JSON，右為 AI 回覆摘要 + 原始 JSON 回應
        var bodyGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        bodyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
        bodyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));

        var grpPayload = new GroupBox
        {
            Text = "Request Body (JSON，GET 請求時忽略)",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(8, 6, 8, 8),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };
        txtOllamaRequestBody = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            AcceptsReturn = true,
            AcceptsTab = true,
            Font = new Font("Consolas", 9.5F, FontStyle.Regular),
            BackColor = Color.FromArgb(248, 250, 252)
        };
        grpPayload.Controls.Add(txtOllamaRequestBody);

        var rightGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(6, 0, 0, 0)
        };
        rightGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 40F));
        rightGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 60F));

        var grpSummary = new GroupBox
        {
            Text = "AI 回覆 / 模型清單摘要",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(8, 6, 8, 8),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };
        txtOllamaSummary = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Regular),
            BackColor = Color.FromArgb(248, 250, 252)
        };
        grpSummary.Controls.Add(txtOllamaSummary);

        var grpRaw = new GroupBox
        {
            Text = "Response Raw JSON",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(8, 6, 8, 8),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };
        txtOllamaResponseRaw = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            Font = new Font("Consolas", 9F, FontStyle.Regular),
            BackColor = Color.FromArgb(15, 23, 42),
            ForeColor = Color.FromArgb(226, 232, 240)
        };
        grpRaw.Controls.Add(txtOllamaResponseRaw);

        rightGrid.Controls.Add(grpSummary, 0, 0);
        rightGrid.Controls.Add(grpRaw, 0, 1);

        bodyGrid.Controls.Add(grpPayload, 0, 0);
        bodyGrid.Controls.Add(rightGrid, 1, 0);

        root.Controls.Add(grpRequest, 0, 0);
        root.Controls.Add(presetFlow, 0, 1);
        root.Controls.Add(bodyGrid, 0, 2);
        tabOllama.Controls.Add(root);
    }

    private void BuildAnythingLlmTab()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.FromArgb(241, 245, 249)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 152F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        // 1. 連線、API Key 與請求設定
        var grpRequest = new GroupBox
        {
            Text = "AnythingLLM RESTful API 請求設定（Bearer API Key 驗證，支援 GET / POST / PUT / DELETE）",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(10, 6, 10, 6),
            Font = new Font("Microsoft JhengHei UI", 9.2F, FontStyle.Bold)
        };

        var reqLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3
        };
        reqLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
        reqLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
        reqLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));

        // 第 1 列：Base URL + Workspace + Status
        var row1 = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0)
        };

        var lblUrl = new Label
        {
            Text = "Base URL：",
            AutoSize = true,
            Margin = new Padding(0, 7, 4, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        txtAnyLlmBaseUrl = new TextBox
        {
            Text = Fx3uMonitor.AnythingLlm.AnythingLlmDefaults.DefaultBaseUrl,
            Width = 220,
            Margin = new Padding(0, 4, 14, 0),
            Font = new Font("Consolas", 9.5F, FontStyle.Regular)
        };

        var lblWs = new Label
        {
            Text = "Workspace：",
            AutoSize = true,
            Margin = new Padding(0, 7, 4, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        cboAnyLlmWorkspace = new ComboBox
        {
            Width = 175,
            DropDownStyle = ComboBoxStyle.DropDown,
            Margin = new Padding(0, 4, 14, 0),
            Font = new Font("Consolas", 9.2F, FontStyle.Regular)
        };
        cboAnyLlmWorkspace.Items.Add(Fx3uMonitor.AnythingLlm.AnythingLlmDefaults.DefaultWorkspace);
        cboAnyLlmWorkspace.Text = Fx3uMonitor.AnythingLlm.AnythingLlmDefaults.DefaultWorkspace;

        lblAnyLlmStatus = new Label
        {
            Text = "狀態：待命中",
            AutoSize = true,
            Margin = new Padding(4, 7, 0, 0),
            ForeColor = Color.FromArgb(100, 116, 139),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };

        row1.Controls.AddRange([lblUrl, txtAnyLlmBaseUrl, lblWs, cboAnyLlmWorkspace, lblAnyLlmStatus]);

        // 第 2 列：API Key + 顯示切換
        var row2 = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0)
        };

        var lblKey = new Label
        {
            Text = "API Key：",
            AutoSize = true,
            Margin = new Padding(0, 7, 4, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        txtAnyLlmApiKey = new TextBox
        {
            Text = Fx3uMonitor.AnythingLlm.AnythingLlmDefaults.DefaultApiKey,
            Width = 340,
            UseSystemPasswordChar = true,
            Margin = new Padding(0, 4, 10, 0),
            Font = new Font("Consolas", 9.5F, FontStyle.Regular)
        };
        chkAnyLlmShowKey = new CheckBox
        {
            Text = "顯示 API Key",
            AutoSize = true,
            Margin = new Padding(0, 6, 0, 0),
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Regular)
        };
        chkAnyLlmShowKey.CheckedChanged += (_, _) =>
        {
            txtAnyLlmApiKey.UseSystemPasswordChar = !chkAnyLlmShowKey.Checked;
        };

        row2.Controls.AddRange([lblKey, txtAnyLlmApiKey, chkAnyLlmShowKey]);

        // 第 3 列：Method + Endpoint + Send / Clear
        var row3 = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0)
        };

        var lblMethod = new Label
        {
            Text = "HTTP 方法：",
            AutoSize = true,
            Margin = new Padding(0, 8, 4, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        cboAnyLlmMethod = new ComboBox
        {
            Width = 90,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Margin = new Padding(0, 5, 12, 0),
            Font = new Font("Consolas", 9.5F, FontStyle.Bold)
        };
        cboAnyLlmMethod.Items.AddRange(["GET", "POST", "PUT", "DELETE"]);
        cboAnyLlmMethod.SelectedIndex = 0;

        var lblEndpoint = new Label
        {
            Text = "Endpoint：",
            AutoSize = true,
            Margin = new Padding(0, 8, 4, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        cboAnyLlmEndpoint = new ComboBox
        {
            Width = 280,
            DropDownStyle = ComboBoxStyle.DropDown,
            Margin = new Padding(0, 5, 14, 0),
            Font = new Font("Consolas", 9.5F, FontStyle.Regular)
        };
        cboAnyLlmEndpoint.Items.AddRange([
            Fx3uMonitor.AnythingLlm.AnythingLlmDefaults.AuthEndpoint,
            Fx3uMonitor.AnythingLlm.AnythingLlmDefaults.WorkspacesEndpoint,
            Fx3uMonitor.AnythingLlm.AnythingLlmDefaults.BuildChatEndpoint(Fx3uMonitor.AnythingLlm.AnythingLlmDefaults.DefaultWorkspace)
        ]);
        cboAnyLlmEndpoint.Text = Fx3uMonitor.AnythingLlm.AnythingLlmDefaults.WorkspacesEndpoint;

        btnAnyLlmSend = new Button
        {
            Text = "送出請求",
            Size = new Size(120, 31),
            Margin = new Padding(0, 2, 8, 0),
            BackColor = Color.FromArgb(37, 99, 235),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnAnyLlmSend.FlatAppearance.BorderSize = 0;
        btnAnyLlmSend.Click += BtnAnyLlmSend_Click;

        btnAnyLlmClear = new Button
        {
            Text = "清除結果",
            Size = new Size(100, 31),
            Margin = new Padding(0, 2, 0, 0),
            BackColor = Color.FromArgb(100, 116, 139),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnAnyLlmClear.FlatAppearance.BorderSize = 0;
        btnAnyLlmClear.Click += (_, _) =>
        {
            txtAnyLlmSummary.Clear();
            txtAnyLlmResponseRaw.Clear();
            lblAnyLlmStatus.Text = "狀態：已清除";
            lblAnyLlmStatus.ForeColor = Color.FromArgb(100, 116, 139);
        };

        row3.Controls.AddRange([lblMethod, cboAnyLlmMethod, lblEndpoint, cboAnyLlmEndpoint, btnAnyLlmSend, btnAnyLlmClear]);

        reqLayout.Controls.Add(row1, 0, 0);
        reqLayout.Controls.Add(row2, 0, 1);
        reqLayout.Controls.Add(row3, 0, 2);
        grpRequest.Controls.Add(reqLayout);

        // 2. 快捷範例工具列
        var presetFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(2, 6, 2, 0)
        };

        var lblPreset = new Label
        {
            Text = "快捷範例：",
            AutoSize = true,
            Margin = new Padding(0, 8, 8, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            ForeColor = Color.FromArgb(51, 65, 85)
        };

        btnAnyLlmPresetAuth = new Button
        {
            Text = "GET /api/v1/auth（驗證）",
            Size = new Size(195, 32),
            Margin = new Padding(0, 0, 8, 0),
            BackColor = Color.FromArgb(16, 185, 129),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnAnyLlmPresetAuth.FlatAppearance.BorderSize = 0;
        btnAnyLlmPresetAuth.Click += BtnAnyLlmPresetAuth_Click;

        btnAnyLlmPresetWorkspaces = new Button
        {
            Text = "GET /api/v1/workspaces（工作區）",
            Size = new Size(235, 32),
            Margin = new Padding(0, 0, 8, 0),
            BackColor = Color.FromArgb(14, 116, 144),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnAnyLlmPresetWorkspaces.FlatAppearance.BorderSize = 0;
        btnAnyLlmPresetWorkspaces.Click += BtnAnyLlmPresetWorkspaces_Click;

        btnAnyLlmPresetChat = new Button
        {
            Text = "POST /api/v1/workspace/chat（對話）",
            Size = new Size(255, 32),
            Margin = new Padding(0, 0, 8, 0),
            BackColor = Color.FromArgb(124, 58, 237),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnAnyLlmPresetChat.FlatAppearance.BorderSize = 0;
        btnAnyLlmPresetChat.Click += BtnAnyLlmPresetChat_Click;

        presetFlow.Controls.AddRange([lblPreset, btnAnyLlmPresetAuth, btnAnyLlmPresetWorkspaces, btnAnyLlmPresetChat]);

        // 3. 左右分割：左為 Request JSON，右為回應摘要 + Raw JSON
        var bodyGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        bodyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
        bodyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));

        var grpPayload = new GroupBox
        {
            Text = "Request Body (JSON，GET 請求時忽略)",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(8, 6, 8, 8),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };
        txtAnyLlmRequestBody = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            AcceptsReturn = true,
            AcceptsTab = true,
            Font = new Font("Consolas", 9.5F, FontStyle.Regular),
            BackColor = Color.FromArgb(248, 250, 252)
        };
        grpPayload.Controls.Add(txtAnyLlmRequestBody);

        var rightGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(6, 0, 0, 0)
        };
        rightGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 42F));
        rightGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 58F));

        var grpSummary = new GroupBox
        {
            Text = "驗證狀態 / Workspace 清單 / AI 回覆摘要",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(8, 6, 8, 8),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };
        txtAnyLlmSummary = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Regular),
            BackColor = Color.FromArgb(248, 250, 252)
        };
        grpSummary.Controls.Add(txtAnyLlmSummary);

        var grpRaw = new GroupBox
        {
            Text = "Response Raw JSON",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(8, 6, 8, 8),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };
        txtAnyLlmResponseRaw = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            Font = new Font("Consolas", 9F, FontStyle.Regular),
            BackColor = Color.FromArgb(15, 23, 42),
            ForeColor = Color.FromArgb(226, 232, 240)
        };
        grpRaw.Controls.Add(txtAnyLlmResponseRaw);

        rightGrid.Controls.Add(grpSummary, 0, 0);
        rightGrid.Controls.Add(grpRaw, 0, 1);

        bodyGrid.Controls.Add(grpPayload, 0, 0);
        bodyGrid.Controls.Add(rightGrid, 1, 0);

        root.Controls.Add(grpRequest, 0, 0);
        root.Controls.Add(presetFlow, 0, 1);
        root.Controls.Add(bodyGrid, 0, 2);
        tabAnythingLlm.Controls.Add(root);
    }

    private void BuildLmStudioTab()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.FromArgb(241, 245, 249)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 118F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        // 1. 連線與請求設定
        var grpRequest = new GroupBox
        {
            Text = "LM Studio RESTful API 請求設定（支援 GET / POST / PUT / DELETE）",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(10, 6, 10, 6),
            Font = new Font("Microsoft JhengHei UI", 9.2F, FontStyle.Bold)
        };

        var reqLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        reqLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
        reqLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));

        var row1 = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0)
        };

        var lblUrl = new Label
        {
            Text = "LM Studio URL：",
            AutoSize = true,
            Margin = new Padding(0, 7, 4, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        txtLmStudioBaseUrl = new TextBox
        {
            Text = Fx3uMonitor.LmStudio.LmStudioDefaults.DefaultBaseUrl,
            Width = 220,
            Margin = new Padding(0, 4, 14, 0),
            Font = new Font("Consolas", 9.5F, FontStyle.Regular)
        };

        var lblModel = new Label
        {
            Text = "預設模型：",
            AutoSize = true,
            Margin = new Padding(0, 7, 4, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        cboLmStudioModel = new ComboBox
        {
            Width = 230,
            DropDownStyle = ComboBoxStyle.DropDown,
            Margin = new Padding(0, 4, 14, 0),
            Font = new Font("Consolas", 9.2F, FontStyle.Regular)
        };
        cboLmStudioModel.Items.Add(Fx3uMonitor.LmStudio.LmStudioDefaults.DefaultModel);
        cboLmStudioModel.Text = Fx3uMonitor.LmStudio.LmStudioDefaults.DefaultModel;

        lblLmStudioStatus = new Label
        {
            Text = "狀態：待命中",
            AutoSize = true,
            Margin = new Padding(4, 7, 0, 0),
            ForeColor = Color.FromArgb(100, 116, 139),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };

        row1.Controls.AddRange([lblUrl, txtLmStudioBaseUrl, lblModel, cboLmStudioModel, lblLmStudioStatus]);

        var row2 = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0)
        };

        var lblMethod = new Label
        {
            Text = "HTTP 方法：",
            AutoSize = true,
            Margin = new Padding(0, 8, 4, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        cboLmStudioMethod = new ComboBox
        {
            Width = 90,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Margin = new Padding(0, 5, 12, 0),
            Font = new Font("Consolas", 9.5F, FontStyle.Bold)
        };
        cboLmStudioMethod.Items.AddRange(["GET", "POST", "PUT", "DELETE"]);
        cboLmStudioMethod.SelectedIndex = 0;

        var lblEndpoint = new Label
        {
            Text = "Endpoint：",
            AutoSize = true,
            Margin = new Padding(0, 8, 4, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        cboLmStudioEndpoint = new ComboBox
        {
            Width = 250,
            DropDownStyle = ComboBoxStyle.DropDown,
            Margin = new Padding(0, 5, 14, 0),
            Font = new Font("Consolas", 9.5F, FontStyle.Regular)
        };
        cboLmStudioEndpoint.Items.AddRange([
            Fx3uMonitor.LmStudio.LmStudioDefaults.ModelsEndpoint,
            Fx3uMonitor.LmStudio.LmStudioDefaults.ChatEndpoint,
            Fx3uMonitor.LmStudio.LmStudioDefaults.ChatCompletionsEndpoint
        ]);
        cboLmStudioEndpoint.Text = Fx3uMonitor.LmStudio.LmStudioDefaults.ModelsEndpoint;

        btnLmStudioSend = new Button
        {
            Text = "送出請求",
            Size = new Size(120, 31),
            Margin = new Padding(0, 2, 8, 0),
            BackColor = Color.FromArgb(37, 99, 235),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnLmStudioSend.FlatAppearance.BorderSize = 0;
        btnLmStudioSend.Click += BtnLmStudioSend_Click;

        btnLmStudioClear = new Button
        {
            Text = "清除結果",
            Size = new Size(100, 31),
            Margin = new Padding(0, 2, 0, 0),
            BackColor = Color.FromArgb(100, 116, 139),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnLmStudioClear.FlatAppearance.BorderSize = 0;
        btnLmStudioClear.Click += (_, _) =>
        {
            txtLmStudioSummary.Clear();
            txtLmStudioResponseRaw.Clear();
            lblLmStudioStatus.Text = "狀態：已清除";
            lblLmStudioStatus.ForeColor = Color.FromArgb(100, 116, 139);
        };

        row2.Controls.AddRange([lblMethod, cboLmStudioMethod, lblEndpoint, cboLmStudioEndpoint, btnLmStudioSend, btnLmStudioClear]);

        reqLayout.Controls.Add(row1, 0, 0);
        reqLayout.Controls.Add(row2, 0, 1);
        grpRequest.Controls.Add(reqLayout);

        // 2. 快捷範例工具列
        var presetFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(2, 6, 2, 0)
        };

        var lblPreset = new Label
        {
            Text = "快捷範例：",
            AutoSize = true,
            Margin = new Padding(0, 8, 8, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            ForeColor = Color.FromArgb(51, 65, 85)
        };

        btnLmStudioPresetModels = new Button
        {
            Text = "GET /api/v1/models（模型清單）",
            Size = new Size(225, 32),
            Margin = new Padding(0, 0, 8, 0),
            BackColor = Color.FromArgb(16, 185, 129),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnLmStudioPresetModels.FlatAppearance.BorderSize = 0;
        btnLmStudioPresetModels.Click += BtnLmStudioPresetModels_Click;

        btnLmStudioPresetChat = new Button
        {
            Text = "POST /api/v1/chat（原生 API）",
            Size = new Size(220, 32),
            Margin = new Padding(0, 0, 8, 0),
            BackColor = Color.FromArgb(234, 88, 12),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnLmStudioPresetChat.FlatAppearance.BorderSize = 0;
        btnLmStudioPresetChat.Click += BtnLmStudioPresetChat_Click;

        btnLmStudioPresetCompletions = new Button
        {
            Text = "POST /v1/chat/completions（OpenAI 相容）",
            Size = new Size(275, 32),
            Margin = new Padding(0, 0, 8, 0),
            BackColor = Color.FromArgb(124, 58, 237),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnLmStudioPresetCompletions.FlatAppearance.BorderSize = 0;
        btnLmStudioPresetCompletions.Click += BtnLmStudioPresetCompletions_Click;

        presetFlow.Controls.AddRange([lblPreset, btnLmStudioPresetModels, btnLmStudioPresetChat, btnLmStudioPresetCompletions]);

        // 3. 左右分割：左為 Request JSON，右為回應摘要 + Raw JSON
        var bodyGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        bodyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
        bodyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));

        var grpPayload = new GroupBox
        {
            Text = "Request Body (JSON，GET 請求時忽略)",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(8, 6, 8, 8),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };
        txtLmStudioRequestBody = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            AcceptsReturn = true,
            AcceptsTab = true,
            Font = new Font("Consolas", 9.5F, FontStyle.Regular),
            BackColor = Color.FromArgb(248, 250, 252)
        };
        grpPayload.Controls.Add(txtLmStudioRequestBody);

        var rightGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(6, 0, 0, 0)
        };
        rightGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 42F));
        rightGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 58F));

        var grpSummary = new GroupBox
        {
            Text = "模型清單 / AI 回覆摘要",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(8, 6, 8, 8),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };
        txtLmStudioSummary = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Regular),
            BackColor = Color.FromArgb(248, 250, 252)
        };
        grpSummary.Controls.Add(txtLmStudioSummary);

        var grpRaw = new GroupBox
        {
            Text = "Response Raw JSON",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(8, 6, 8, 8),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };
        txtLmStudioResponseRaw = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            Font = new Font("Consolas", 9F, FontStyle.Regular),
            BackColor = Color.FromArgb(15, 23, 42),
            ForeColor = Color.FromArgb(226, 232, 240)
        };
        grpRaw.Controls.Add(txtLmStudioResponseRaw);

        rightGrid.Controls.Add(grpSummary, 0, 0);
        rightGrid.Controls.Add(grpRaw, 0, 1);

        bodyGrid.Controls.Add(grpPayload, 0, 0);
        bodyGrid.Controls.Add(rightGrid, 1, 0);

        root.Controls.Add(grpRequest, 0, 0);
        root.Controls.Add(presetFlow, 0, 1);
        root.Controls.Add(bodyGrid, 0, 2);
        tabLmStudio.Controls.Add(root);
    }

    private void BuildGeminiTab()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.FromArgb(241, 245, 249)
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 152F));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        // 1. 連線、API Key 與請求設定
        var grpRequest = new GroupBox
        {
            Text = "Google Gemini RESTful API 請求設定（自動附加 ?key=，支援 GET / POST / PUT / DELETE）",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(10, 6, 10, 6),
            Font = new Font("Microsoft JhengHei UI", 9.2F, FontStyle.Bold)
        };

        var reqLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3
        };
        reqLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
        reqLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
        reqLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));

        var row1 = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0)
        };

        var lblUrl = new Label
        {
            Text = "Base URL：",
            AutoSize = true,
            Margin = new Padding(0, 7, 4, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        txtGeminiBaseUrl = new TextBox
        {
            Text = Fx3uMonitor.Gemini.GeminiDefaults.DefaultBaseUrl,
            Width = 310,
            Margin = new Padding(0, 4, 14, 0),
            Font = new Font("Consolas", 9.5F, FontStyle.Regular)
        };

        var lblModel = new Label
        {
            Text = "模型：",
            AutoSize = true,
            Margin = new Padding(0, 7, 4, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        cboGeminiModel = new ComboBox
        {
            Width = 210,
            DropDownStyle = ComboBoxStyle.DropDown,
            Margin = new Padding(0, 4, 14, 0),
            Font = new Font("Consolas", 9.2F, FontStyle.Regular)
        };
        cboGeminiModel.Items.Add(Fx3uMonitor.Gemini.GeminiDefaults.DefaultModel);
        cboGeminiModel.Text = Fx3uMonitor.Gemini.GeminiDefaults.DefaultModel;

        lblGeminiStatus = new Label
        {
            Text = "狀態：待命中",
            AutoSize = true,
            Margin = new Padding(4, 7, 0, 0),
            ForeColor = Color.FromArgb(100, 116, 139),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };

        row1.Controls.AddRange([lblUrl, txtGeminiBaseUrl, lblModel, cboGeminiModel, lblGeminiStatus]);

        var row2 = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0)
        };

        var lblKey = new Label
        {
            Text = "API Key：",
            AutoSize = true,
            Margin = new Padding(0, 7, 4, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        txtGeminiApiKey = new TextBox
        {
            Text = Fx3uMonitor.Gemini.GeminiDefaults.LoadApiKey(),
            Width = 370,
            UseSystemPasswordChar = true,
            Margin = new Padding(0, 4, 10, 0),
            Font = new Font("Consolas", 9.5F, FontStyle.Regular)
        };
        chkGeminiShowKey = new CheckBox
        {
            Text = "顯示 API Key",
            AutoSize = true,
            Margin = new Padding(0, 6, 0, 0),
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Regular)
        };
        chkGeminiShowKey.CheckedChanged += (_, _) =>
        {
            txtGeminiApiKey.UseSystemPasswordChar = !chkGeminiShowKey.Checked;
        };

        row2.Controls.AddRange([lblKey, txtGeminiApiKey, chkGeminiShowKey]);

        var row3 = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = new Padding(0)
        };

        var lblMethod = new Label
        {
            Text = "HTTP 方法：",
            AutoSize = true,
            Margin = new Padding(0, 8, 4, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        cboGeminiMethod = new ComboBox
        {
            Width = 90,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Margin = new Padding(0, 5, 12, 0),
            Font = new Font("Consolas", 9.5F, FontStyle.Bold)
        };
        cboGeminiMethod.Items.AddRange(["GET", "POST", "PUT", "DELETE"]);
        cboGeminiMethod.SelectedIndex = 0;

        var lblEndpoint = new Label
        {
            Text = "Endpoint：",
            AutoSize = true,
            Margin = new Padding(0, 8, 4, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular)
        };
        cboGeminiEndpoint = new ComboBox
        {
            Width = 360,
            DropDownStyle = ComboBoxStyle.DropDown,
            Margin = new Padding(0, 5, 14, 0),
            Font = new Font("Consolas", 9.5F, FontStyle.Regular)
        };
        cboGeminiEndpoint.Items.AddRange([
            Fx3uMonitor.Gemini.GeminiDefaults.ModelsEndpoint,
            Fx3uMonitor.Gemini.GeminiDefaults.BuildGenerateContentEndpoint(Fx3uMonitor.Gemini.GeminiDefaults.DefaultModel)
        ]);
        cboGeminiEndpoint.Text = Fx3uMonitor.Gemini.GeminiDefaults.ModelsEndpoint;

        btnGeminiSend = new Button
        {
            Text = "送出請求",
            Size = new Size(120, 31),
            Margin = new Padding(0, 2, 8, 0),
            BackColor = Color.FromArgb(37, 99, 235),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnGeminiSend.FlatAppearance.BorderSize = 0;
        btnGeminiSend.Click += BtnGeminiSend_Click;

        btnGeminiClear = new Button
        {
            Text = "清除結果",
            Size = new Size(100, 31),
            Margin = new Padding(0, 2, 0, 0),
            BackColor = Color.FromArgb(100, 116, 139),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnGeminiClear.FlatAppearance.BorderSize = 0;
        btnGeminiClear.Click += (_, _) =>
        {
            txtGeminiSummary.Clear();
            txtGeminiResponseRaw.Clear();
            lblGeminiStatus.Text = "狀態：已清除";
            lblGeminiStatus.ForeColor = Color.FromArgb(100, 116, 139);
        };

        row3.Controls.AddRange([lblMethod, cboGeminiMethod, lblEndpoint, cboGeminiEndpoint, btnGeminiSend, btnGeminiClear]);

        reqLayout.Controls.Add(row1, 0, 0);
        reqLayout.Controls.Add(row2, 0, 1);
        reqLayout.Controls.Add(row3, 0, 2);
        grpRequest.Controls.Add(reqLayout);

        // 2. 快捷範例工具列
        var presetFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(2, 6, 2, 0)
        };

        var lblPreset = new Label
        {
            Text = "快捷範例：",
            AutoSize = true,
            Margin = new Padding(0, 8, 8, 0),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            ForeColor = Color.FromArgb(51, 65, 85)
        };

        btnGeminiPresetModels = new Button
        {
            Text = "GET /v1beta/models（可用模型）",
            Size = new Size(235, 32),
            Margin = new Padding(0, 0, 8, 0),
            BackColor = Color.FromArgb(16, 185, 129),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnGeminiPresetModels.FlatAppearance.BorderSize = 0;
        btnGeminiPresetModels.Click += BtnGeminiPresetModels_Click;

        btnGeminiPresetGenerate = new Button
        {
            Text = "POST :generateContent（生成內容）",
            Size = new Size(255, 32),
            Margin = new Padding(0, 0, 8, 0),
            BackColor = Color.FromArgb(124, 58, 237),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 8.8F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btnGeminiPresetGenerate.FlatAppearance.BorderSize = 0;
        btnGeminiPresetGenerate.Click += BtnGeminiPresetGenerate_Click;

        presetFlow.Controls.AddRange([lblPreset, btnGeminiPresetModels, btnGeminiPresetGenerate]);

        // 3. 左右分割
        var bodyGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        bodyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
        bodyGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));

        var grpPayload = new GroupBox
        {
            Text = "Request Body (JSON，GET 請求時忽略)",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(8, 6, 8, 8),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };
        txtGeminiRequestBody = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            AcceptsReturn = true,
            AcceptsTab = true,
            Font = new Font("Consolas", 9.5F, FontStyle.Regular),
            BackColor = Color.FromArgb(248, 250, 252)
        };
        grpPayload.Controls.Add(txtGeminiRequestBody);

        var rightGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(6, 0, 0, 0)
        };
        rightGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 42F));
        rightGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 58F));

        var grpSummary = new GroupBox
        {
            Text = "可用模型清單 / AI 生成回覆摘要",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(8, 6, 8, 8),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };
        txtGeminiSummary = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Regular),
            BackColor = Color.FromArgb(248, 250, 252)
        };
        grpSummary.Controls.Add(txtGeminiSummary);

        var grpRaw = new GroupBox
        {
            Text = "Response Raw JSON",
            Dock = DockStyle.Fill,
            BackColor = Color.White,
            Padding = new Padding(8, 6, 8, 8),
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold)
        };
        txtGeminiResponseRaw = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = false,
            Font = new Font("Consolas", 9F, FontStyle.Regular),
            BackColor = Color.FromArgb(15, 23, 42),
            ForeColor = Color.FromArgb(226, 232, 240)
        };
        grpRaw.Controls.Add(txtGeminiResponseRaw);

        rightGrid.Controls.Add(grpSummary, 0, 0);
        rightGrid.Controls.Add(grpRaw, 0, 1);

        bodyGrid.Controls.Add(grpPayload, 0, 0);
        bodyGrid.Controls.Add(rightGrid, 1, 0);

        root.Controls.Add(grpRequest, 0, 0);
        root.Controls.Add(presetFlow, 0, 1);
        root.Controls.Add(bodyGrid, 0, 2);
        tabGemini.Controls.Add(root);
    }
}
