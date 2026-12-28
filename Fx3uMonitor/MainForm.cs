using System.Diagnostics;
using System.Text.Json;
using Fx3uMonitor.AnythingLlm;
using Fx3uMonitor.Automation;
using Fx3uMonitor.DigitalTwin;
using Fx3uMonitor.Epson;
using Fx3uMonitor.Gemini;
using Fx3uMonitor.LmStudio;
using Fx3uMonitor.Ollama;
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
    private bool _isPusherTestRunning;
    private bool _softStartResetPendingPulse;
    private MachineState? _lastLoggedAutoState;
    private WorkflowMonitorForm? _workflowForm;
    private SourceCodeTraceForm? _sourceTraceForm;
    private Mech03Snapshot? _lastAutoSnapshot;
    private PanelInputs _lastPanelInputs;

    // ===== Step 3 3D 數位孿生本機伺服器 =====
    private DigitalTwinServer? _digitalTwinServer;

    // ===== 視覺辨識 (Teachable Machine) 虛實同動狀態 =====
    private bool _visionControlActive;
    private string _visionLabel = "NULL";
    private double _visionConfidence;
    private int _visionFeedSeq;
    private string? _visionFeedMaterial;
    private string? _visionFeedNotchSide;
    private int _autoTriggerSeq;

    // ===== Epson RC+ 7.0 (C4 入料) 連線客戶端 =====
    private readonly EpsonRcClient _epsonClient = new();

    // ===== Ollama RESTful API 客戶端 =====
    private readonly OllamaClient _ollamaClient = new();

    // ===== AnythingLLM RESTful API 客戶端 =====
    private readonly AnythingLlmClient _anythingLlmClient = new();

    // ===== LM Studio RESTful API 客戶端 =====
    private readonly LmStudioClient _lmStudioClient = new();

    // ===== Google Gemini RESTful API 客戶端 =====
    private readonly GeminiClient _geminiClient = new();

    // ===== 機丙第三題完成出料 → 本地端 LLM 通知狀態 =====
    private int _lastNotifiedCompletedCycles;
    private readonly List<string> _autoLlmReplyHistory = [];

    public MainForm()
    {
        InitializeComponent();
        RefreshAvailablePorts();
        UpdateConnectionUiState(false);
        UpdateSoftPanelEnabledState();
        InitEpsonClientEvents();
        InitOllamaClientEvents();
        InitAnythingLlmClientEvents();
        InitLmStudioClientEvents();
        InitGeminiClientEvents();
    }

    private void InitGeminiClientEvents()
    {
        _geminiClient.LogEmitted += AppendLog;
        cboGeminiModel.SelectedIndexChanged += (_, _) =>
        {
            if (cboGeminiEndpoint.Text.Contains(":generateContent", StringComparison.OrdinalIgnoreCase))
            {
                cboGeminiEndpoint.Text = GeminiDefaults.BuildGenerateContentEndpoint(cboGeminiModel.Text);
            }
        };
    }

    private void BtnGeminiPresetModels_Click(object? sender, EventArgs e)
    {
        cboGeminiMethod.SelectedItem = "GET";
        cboGeminiEndpoint.Text = GeminiDefaults.ModelsEndpoint;
        txtGeminiRequestBody.Text = string.Empty;
    }

    private void BtnGeminiPresetGenerate_Click(object? sender, EventArgs e)
    {
        cboGeminiMethod.SelectedItem = "POST";
        cboGeminiEndpoint.Text = GeminiDefaults.BuildGenerateContentEndpoint(cboGeminiModel.Text);
        txtGeminiRequestBody.Text = GeminiDefaults.ToPrettyJson(GeminiDefaults.CreateSampleGenerateRequest());
    }

    private async void BtnGeminiSend_Click(object? sender, EventArgs e)
    {
        string baseUrl = txtGeminiBaseUrl.Text.Trim();
        string apiKey = txtGeminiApiKey.Text.Trim();
        string endpoint = cboGeminiEndpoint.Text.Trim();
        string methodText = cboGeminiMethod.SelectedItem?.ToString() ?? "GET";
        string body = txtGeminiRequestBody.Text;

        try
        {
            _geminiClient.Configure(baseUrl, apiKey);
        }
        catch (Exception ex)
        {
            lblGeminiStatus.Text = "狀態：位址錯誤";
            lblGeminiStatus.ForeColor = Color.FromArgb(220, 38, 38);
            txtGeminiSummary.Text = ex.Message;
            return;
        }

        btnGeminiSend.Enabled = false;
        lblGeminiStatus.Text = $"狀態：呼叫 {methodText} {endpoint} 中…";
        lblGeminiStatus.ForeColor = Color.FromArgb(37, 99, 235);
        txtGeminiSummary.Text = "等待 Gemini 回應中…";
        txtGeminiResponseRaw.Clear();

        try
        {
            var httpMethod = new HttpMethod(methodText);
            RestApiResult result = await _geminiClient.SendRawAsync(httpMethod, endpoint, body);

            txtGeminiResponseRaw.Text = string.IsNullOrWhiteSpace(result.FormattedBody)
                ? (result.ErrorMessage ?? string.Empty)
                : result.FormattedBody;

            if (result.IsSuccess)
            {
                lblGeminiStatus.Text = $"狀態：HTTP {result.StatusCode} {result.ReasonPhrase}（{result.ElapsedMs} ms）";
                lblGeminiStatus.ForeColor = Color.FromArgb(21, 128, 61);
                txtGeminiSummary.Text = BuildGeminiResponseSummary(endpoint, result.RawBody);
            }
            else
            {
                lblGeminiStatus.Text = $"狀態：失敗 {(result.StatusCode > 0 ? $"HTTP {result.StatusCode}" : "連線錯誤")}（{result.ElapsedMs} ms）";
                lblGeminiStatus.ForeColor = Color.FromArgb(220, 38, 38);
                txtGeminiSummary.Text = result.ErrorMessage ?? "請求失敗";
            }
        }
        finally
        {
            if (!IsDisposed)
            {
                btnGeminiSend.Enabled = true;
            }
        }
    }

    private string BuildGeminiResponseSummary(string endpoint, string rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return "（無回應內容）";
        }

        try
        {
            if (endpoint.Contains("/models", StringComparison.OrdinalIgnoreCase) &&
                !endpoint.Contains(":generateContent", StringComparison.OrdinalIgnoreCase))
            {
                GeminiModelsResponse? modelsResp = JsonSerializer.Deserialize<GeminiModelsResponse>(rawJson, GeminiDefaults.JsonOptions);
                if (modelsResp?.Models is { Count: > 0 })
                {
                    string selectedModel = GeminiDefaults.NormalizeModelName(cboGeminiModel.Text);
                    var genModels = modelsResp.Models
                        .Where(m => m.SupportedGenerationMethods?.Contains("generateContent") == true)
                        .ToList();
                    var listForDropdown = genModels.Count > 0 ? genModels : modelsResp.Models;

                    cboGeminiModel.Items.Clear();
                    foreach (GeminiModelInfo m in listForDropdown)
                    {
                        cboGeminiModel.Items.Add(m.ShortName);
                    }
                    cboGeminiModel.Text = listForDropdown.Any(m => m.ShortName == selectedModel)
                        ? selectedModel
                        : listForDropdown[0].ShortName;

                    return $"共找到 {modelsResp.Models.Count} 個可用模型（支援 generateContent：{genModels.Count} 個）：{Environment.NewLine}" +
                        string.Join(Environment.NewLine, modelsResp.Models.Select(m =>
                            $"• {m.ShortName}  ({m.DisplayName ?? ""})"));
                }
                return "未找到任何可用模型。";
            }

            if (endpoint.Contains(":generateContent", StringComparison.OrdinalIgnoreCase))
            {
                GeminiGenerateResponse? gen = JsonSerializer.Deserialize<GeminiGenerateResponse>(rawJson, GeminiDefaults.JsonOptions);
                if (gen is not null)
                {
                    return gen.ExtractText();
                }
            }
        }
        catch (Exception ex)
        {
            return $"摘要解析失敗：{ex.Message}";
        }

        return "已收到 JSON 回應，請檢視下方 Raw JSON。";
    }

    private void InitLmStudioClientEvents()
    {
        _lmStudioClient.LogEmitted += AppendLog;
        cboLmStudioModel.SelectedIndexChanged += (_, _) =>
        {
            string selectedModel = cboLmStudioModel.Text.Trim();
            if (string.IsNullOrWhiteSpace(selectedModel) || string.IsNullOrWhiteSpace(txtLmStudioRequestBody.Text))
            {
                return;
            }

            try
            {
                if (System.Text.Json.Nodes.JsonNode.Parse(txtLmStudioRequestBody.Text) is System.Text.Json.Nodes.JsonObject obj &&
                    obj.ContainsKey("model"))
                {
                    obj["model"] = selectedModel;
                    txtLmStudioRequestBody.Text = obj.ToJsonString(LmStudioDefaults.JsonOptions);
                }
            }
            catch
            {
                // 若使用者正在編輯非合法 JSON，忽略自動替換
            }
        };
    }

    private void BtnLmStudioPresetModels_Click(object? sender, EventArgs e)
    {
        cboLmStudioMethod.SelectedItem = "GET";
        cboLmStudioEndpoint.Text = LmStudioDefaults.ModelsEndpoint;
        txtLmStudioRequestBody.Text = string.Empty;
    }

    private void BtnLmStudioPresetChat_Click(object? sender, EventArgs e)
    {
        cboLmStudioMethod.SelectedItem = "POST";
        cboLmStudioEndpoint.Text = LmStudioDefaults.ChatEndpoint;
        txtLmStudioRequestBody.Text = LmStudioDefaults.ToPrettyJson(LmStudioDefaults.CreateSampleChatRequest(cboLmStudioModel.Text));
    }

    private void BtnLmStudioPresetCompletions_Click(object? sender, EventArgs e)
    {
        cboLmStudioMethod.SelectedItem = "POST";
        cboLmStudioEndpoint.Text = LmStudioDefaults.ChatCompletionsEndpoint;
        txtLmStudioRequestBody.Text = LmStudioDefaults.ToPrettyJson(LmStudioDefaults.CreateSampleChatCompletionsRequest(cboLmStudioModel.Text));
    }

    private async void BtnLmStudioSend_Click(object? sender, EventArgs e)
    {
        string baseUrl = txtLmStudioBaseUrl.Text.Trim();
        string endpoint = cboLmStudioEndpoint.Text.Trim();
        string methodText = cboLmStudioMethod.SelectedItem?.ToString() ?? "GET";
        string body = txtLmStudioRequestBody.Text;

        try
        {
            _lmStudioClient.SetBaseUrl(baseUrl);
        }
        catch (Exception ex)
        {
            lblLmStudioStatus.Text = "狀態：位址錯誤";
            lblLmStudioStatus.ForeColor = Color.FromArgb(220, 38, 38);
            txtLmStudioSummary.Text = ex.Message;
            return;
        }

        btnLmStudioSend.Enabled = false;
        lblLmStudioStatus.Text = $"狀態：呼叫 {methodText} {endpoint} 中…";
        lblLmStudioStatus.ForeColor = Color.FromArgb(37, 99, 235);
        txtLmStudioSummary.Text = "等待 LM Studio 回應中…";
        txtLmStudioResponseRaw.Clear();

        try
        {
            var httpMethod = new HttpMethod(methodText);
            RestApiResult result = await _lmStudioClient.SendRawAsync(httpMethod, endpoint, body);

            txtLmStudioResponseRaw.Text = string.IsNullOrWhiteSpace(result.FormattedBody)
                ? (result.ErrorMessage ?? string.Empty)
                : result.FormattedBody;

            if (result.IsSuccess)
            {
                lblLmStudioStatus.Text = $"狀態：HTTP {result.StatusCode} {result.ReasonPhrase}（{result.ElapsedMs} ms）";
                lblLmStudioStatus.ForeColor = Color.FromArgb(21, 128, 61);
                txtLmStudioSummary.Text = BuildLmStudioResponseSummary(endpoint, result.RawBody);
            }
            else
            {
                lblLmStudioStatus.Text = $"狀態：失敗 {(result.StatusCode > 0 ? $"HTTP {result.StatusCode}" : "連線錯誤")}（{result.ElapsedMs} ms）";
                lblLmStudioStatus.ForeColor = Color.FromArgb(220, 38, 38);
                txtLmStudioSummary.Text = result.ErrorMessage ?? "請求失敗";
            }
        }
        finally
        {
            if (!IsDisposed)
            {
                btnLmStudioSend.Enabled = true;
            }
        }
    }

    private string BuildLmStudioResponseSummary(string endpoint, string rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return "（無回應內容）";
        }

        try
        {
            if (endpoint.Contains("/api/v1/models", StringComparison.OrdinalIgnoreCase))
            {
                LmStudioModelsResponse? modelsResp = JsonSerializer.Deserialize<LmStudioModelsResponse>(rawJson, LmStudioDefaults.JsonOptions);
                if (modelsResp?.Models is { Count: > 0 })
                {
                    string selectedModel = cboLmStudioModel.Text;
                    cboLmStudioModel.Items.Clear();
                    foreach (LmStudioModelInfo m in modelsResp.Models)
                    {
                        cboLmStudioModel.Items.Add(m.Key);
                    }
                    cboLmStudioModel.Text = modelsResp.Models.Any(m => m.Key == selectedModel)
                        ? selectedModel
                        : modelsResp.Models[0].Key;

                    return $"共找到 {modelsResp.Models.Count} 個模型：{Environment.NewLine}" +
                        string.Join(Environment.NewLine, modelsResp.Models.Select(m =>
                            $"• {m.Key}  ({m.SizeBytes / 1_073_741_824.0:0.00} GB, {m.ParamsString ?? m.Type ?? "?"})"));
                }
                return "未找到任何模型。";
            }

            if (endpoint.Contains("/chat/completions", StringComparison.OrdinalIgnoreCase))
            {
                LmStudioChatCompletionsResponse? comp = JsonSerializer.Deserialize<LmStudioChatCompletionsResponse>(rawJson, LmStudioDefaults.JsonOptions);
                if (comp is not null)
                {
                    return comp.ExtractAssistantText();
                }
            }

            if (endpoint.Contains("/api/v1/chat", StringComparison.OrdinalIgnoreCase))
            {
                LmStudioChatResponse? chat = JsonSerializer.Deserialize<LmStudioChatResponse>(rawJson, LmStudioDefaults.JsonOptions);
                if (chat is not null)
                {
                    return chat.ExtractMessageText();
                }
            }
        }
        catch (Exception ex)
        {
            return $"摘要解析失敗：{ex.Message}";
        }

        return "已收到 JSON 回應，請檢視下方 Raw JSON。";
    }

    private void InitAnythingLlmClientEvents()
    {
        _anythingLlmClient.LogEmitted += AppendLog;
        cboAnyLlmWorkspace.SelectedIndexChanged += (_, _) =>
        {
            if (cboAnyLlmEndpoint.Text.Contains("/chat", StringComparison.OrdinalIgnoreCase))
            {
                cboAnyLlmEndpoint.Text = AnythingLlmDefaults.BuildChatEndpoint(cboAnyLlmWorkspace.Text);
            }
        };
    }

    private void BtnAnyLlmPresetAuth_Click(object? sender, EventArgs e)
    {
        cboAnyLlmMethod.SelectedItem = "GET";
        cboAnyLlmEndpoint.Text = AnythingLlmDefaults.AuthEndpoint;
        txtAnyLlmRequestBody.Text = string.Empty;
    }

    private void BtnAnyLlmPresetWorkspaces_Click(object? sender, EventArgs e)
    {
        cboAnyLlmMethod.SelectedItem = "GET";
        cboAnyLlmEndpoint.Text = AnythingLlmDefaults.WorkspacesEndpoint;
        txtAnyLlmRequestBody.Text = string.Empty;
    }

    private void BtnAnyLlmPresetChat_Click(object? sender, EventArgs e)
    {
        cboAnyLlmMethod.SelectedItem = "POST";
        cboAnyLlmEndpoint.Text = AnythingLlmDefaults.BuildChatEndpoint(cboAnyLlmWorkspace.Text);
        txtAnyLlmRequestBody.Text = AnythingLlmDefaults.ToPrettyJson(AnythingLlmDefaults.CreateSampleChatRequest());
    }

    private async void BtnAnyLlmSend_Click(object? sender, EventArgs e)
    {
        string baseUrl = txtAnyLlmBaseUrl.Text.Trim();
        string apiKey = txtAnyLlmApiKey.Text.Trim();
        string endpoint = cboAnyLlmEndpoint.Text.Trim();
        string methodText = cboAnyLlmMethod.SelectedItem?.ToString() ?? "GET";
        string body = txtAnyLlmRequestBody.Text;

        try
        {
            _anythingLlmClient.Configure(baseUrl, apiKey);
        }
        catch (Exception ex)
        {
            lblAnyLlmStatus.Text = "狀態：位址錯誤";
            lblAnyLlmStatus.ForeColor = Color.FromArgb(220, 38, 38);
            txtAnyLlmSummary.Text = ex.Message;
            return;
        }

        btnAnyLlmSend.Enabled = false;
        lblAnyLlmStatus.Text = $"狀態：呼叫 {methodText} {endpoint} 中…";
        lblAnyLlmStatus.ForeColor = Color.FromArgb(37, 99, 235);
        txtAnyLlmSummary.Text = "等待 AnythingLLM 回應中…";
        txtAnyLlmResponseRaw.Clear();

        try
        {
            var httpMethod = new HttpMethod(methodText);
            RestApiResult result = await _anythingLlmClient.SendRawAsync(httpMethod, endpoint, body);

            txtAnyLlmResponseRaw.Text = string.IsNullOrWhiteSpace(result.FormattedBody)
                ? (result.ErrorMessage ?? string.Empty)
                : result.FormattedBody;

            if (result.IsSuccess)
            {
                lblAnyLlmStatus.Text = $"狀態：HTTP {result.StatusCode} {result.ReasonPhrase}（{result.ElapsedMs} ms）";
                lblAnyLlmStatus.ForeColor = Color.FromArgb(21, 128, 61);
                txtAnyLlmSummary.Text = BuildAnythingLlmResponseSummary(endpoint, result.RawBody);
            }
            else
            {
                lblAnyLlmStatus.Text = $"狀態：失敗 {(result.StatusCode > 0 ? $"HTTP {result.StatusCode}" : "連線錯誤")}（{result.ElapsedMs} ms）";
                lblAnyLlmStatus.ForeColor = Color.FromArgb(220, 38, 38);
                txtAnyLlmSummary.Text = result.ErrorMessage ?? "請求失敗";
            }
        }
        finally
        {
            if (!IsDisposed)
            {
                btnAnyLlmSend.Enabled = true;
            }
        }
    }

    private string BuildAnythingLlmResponseSummary(string endpoint, string rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return "（無回應內容）";
        }

        try
        {
            if (endpoint.Contains("/auth", StringComparison.OrdinalIgnoreCase))
            {
                AnythingLlmAuthResponse? auth = JsonSerializer.Deserialize<AnythingLlmAuthResponse>(rawJson, AnythingLlmDefaults.JsonOptions);
                if (auth is not null)
                {
                    string scopes = auth.Scopes is { Count: > 0 } ? string.Join(", ", auth.Scopes) : "無";
                    return $"驗證結果：{(auth.Authenticated ? "✅ 已驗證 (authenticated: true)" : "❌ 驗證失敗")}{Environment.NewLine}權限範圍 (scopes)：{scopes}";
                }
            }

            if (endpoint.Contains("/workspaces", StringComparison.OrdinalIgnoreCase))
            {
                AnythingLlmWorkspacesResponse? wsResp = JsonSerializer.Deserialize<AnythingLlmWorkspacesResponse>(rawJson, AnythingLlmDefaults.JsonOptions);
                if (wsResp?.Workspaces is { Count: > 0 })
                {
                    string selectedWs = cboAnyLlmWorkspace.Text;
                    cboAnyLlmWorkspace.Items.Clear();
                    foreach (AnythingLlmWorkspaceInfo w in wsResp.Workspaces)
                    {
                        cboAnyLlmWorkspace.Items.Add(w.Slug);
                    }
                    cboAnyLlmWorkspace.Text = wsResp.Workspaces.Any(w => w.Slug == selectedWs)
                        ? selectedWs
                        : wsResp.Workspaces[0].Slug;

                    return $"共找到 {wsResp.Workspaces.Count} 個 Workspace：{Environment.NewLine}" +
                        string.Join(Environment.NewLine, wsResp.Workspaces.Select(w => $"• {w.Name}  (slug: {w.Slug}, id: {w.Id})"));
                }
                return "未找到任何 Workspace。";
            }

            if (endpoint.Contains("/chat", StringComparison.OrdinalIgnoreCase))
            {
                AnythingLlmChatResponse? chat = JsonSerializer.Deserialize<AnythingLlmChatResponse>(rawJson, AnythingLlmDefaults.JsonOptions);
                if (chat is not null)
                {
                    return !string.IsNullOrWhiteSpace(chat.Error)
                        ? $"錯誤：{chat.Error}"
                        : (chat.TextResponse ?? string.Empty);
                }
            }
        }
        catch (Exception ex)
        {
            return $"摘要解析失敗：{ex.Message}";
        }

        return "已收到 JSON 回應，請檢視下方 Raw JSON。";
    }

    private void InitOllamaClientEvents()
    {
        _ollamaClient.LogEmitted += AppendLog;
        cboOllamaModel.SelectedIndexChanged += CboOllamaModel_SelectedIndexChanged;
    }

    private void CboOllamaModel_SelectedIndexChanged(object? sender, EventArgs e)
    {
        string selectedModel = cboOllamaModel.Text.Trim();
        if (string.IsNullOrWhiteSpace(selectedModel) || string.IsNullOrWhiteSpace(txtOllamaRequestBody.Text))
        {
            return;
        }

        try
        {
            if (System.Text.Json.Nodes.JsonNode.Parse(txtOllamaRequestBody.Text) is System.Text.Json.Nodes.JsonObject obj &&
                obj.ContainsKey("model"))
            {
                obj["model"] = selectedModel;
                txtOllamaRequestBody.Text = obj.ToJsonString(OllamaApiDefaults.JsonOptions);
            }
        }
        catch
        {
            // 若使用者正在編輯非合法 JSON，忽略自動替換
        }
    }

    private void BtnOllamaPresetTags_Click(object? sender, EventArgs e)
    {
        cboOllamaMethod.SelectedItem = "GET";
        cboOllamaEndpoint.Text = OllamaApiDefaults.TagsEndpoint;
        txtOllamaRequestBody.Text = string.Empty;
    }

    private void BtnOllamaPresetGenerate_Click(object? sender, EventArgs e)
    {
        cboOllamaMethod.SelectedItem = "POST";
        cboOllamaEndpoint.Text = OllamaApiDefaults.GenerateEndpoint;
        var sample = OllamaApiDefaults.CreateSampleGenerateRequest(cboOllamaModel.Text);
        txtOllamaRequestBody.Text = OllamaApiDefaults.ToPrettyJson(sample);
    }

    private void BtnOllamaPresetChat_Click(object? sender, EventArgs e)
    {
        cboOllamaMethod.SelectedItem = "POST";
        cboOllamaEndpoint.Text = OllamaApiDefaults.ChatEndpoint;
        var sample = OllamaApiDefaults.CreateSampleChatRequest(cboOllamaModel.Text);
        txtOllamaRequestBody.Text = OllamaApiDefaults.ToPrettyJson(sample);
    }

    private async void BtnOllamaSend_Click(object? sender, EventArgs e)
    {
        string baseUrl = txtOllamaBaseUrl.Text.Trim();
        string endpoint = cboOllamaEndpoint.Text.Trim();
        string methodText = cboOllamaMethod.SelectedItem?.ToString() ?? "GET";
        string body = txtOllamaRequestBody.Text;

        try
        {
            _ollamaClient.SetBaseUrl(baseUrl);
        }
        catch (Exception ex)
        {
            lblOllamaStatus.Text = $"狀態：位址錯誤";
            lblOllamaStatus.ForeColor = Color.FromArgb(220, 38, 38);
            txtOllamaSummary.Text = ex.Message;
            return;
        }

        btnOllamaSend.Enabled = false;
        lblOllamaStatus.Text = $"狀態：呼叫 {methodText} {endpoint} 中…";
        lblOllamaStatus.ForeColor = Color.FromArgb(37, 99, 235);
        txtOllamaSummary.Text = "等待 Ollama 回應中…";
        txtOllamaResponseRaw.Clear();

        try
        {
            var httpMethod = new HttpMethod(methodText);
            RestApiResult result = await _ollamaClient.SendRawAsync(httpMethod, endpoint, body);

            txtOllamaResponseRaw.Text = string.IsNullOrWhiteSpace(result.FormattedBody)
                ? (result.ErrorMessage ?? string.Empty)
                : result.FormattedBody;

            if (result.IsSuccess)
            {
                lblOllamaStatus.Text = $"狀態：HTTP {result.StatusCode} {result.ReasonPhrase}（{result.ElapsedMs} ms）";
                lblOllamaStatus.ForeColor = Color.FromArgb(21, 128, 61);
                txtOllamaSummary.Text = BuildOllamaResponseSummary(endpoint, result.RawBody);
            }
            else
            {
                lblOllamaStatus.Text = $"狀態：失敗 {(result.StatusCode > 0 ? $"HTTP {result.StatusCode}" : "連線錯誤")}（{result.ElapsedMs} ms）";
                lblOllamaStatus.ForeColor = Color.FromArgb(220, 38, 38);
                txtOllamaSummary.Text = result.ErrorMessage ?? "請求失敗";
            }
        }
        finally
        {
            if (!IsDisposed)
            {
                btnOllamaSend.Enabled = true;
            }
        }
    }

    private string BuildOllamaResponseSummary(string endpoint, string rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return "（無回應內容）";
        }

        try
        {
            if (endpoint.Contains("/api/tags", StringComparison.OrdinalIgnoreCase))
            {
                OllamaTagsResponse? tags = JsonSerializer.Deserialize<OllamaTagsResponse>(rawJson, OllamaApiDefaults.JsonOptions);
                if (tags?.Models is { Count: > 0 })
                {
                    var supportedInstalled = tags.Models
                        .Where(m => OllamaApiDefaults.IsSupportedModel(m.Name))
                        .ToList();
                    var otherInstalled = tags.Models
                        .Where(m => !OllamaApiDefaults.IsSupportedModel(m.Name))
                        .ToList();

                    string selectedModel = cboOllamaModel.Text;
                    cboOllamaModel.Items.Clear();
                    var dropdownModels = supportedInstalled.Count > 0
                        ? supportedInstalled.Select(m => m.Name).ToList()
                        : OllamaApiDefaults.SupportedModels.ToList();
                    foreach (string name in dropdownModels)
                    {
                        cboOllamaModel.Items.Add(name);
                    }
                    cboOllamaModel.Text = dropdownModels.Contains(selectedModel)
                        ? selectedModel
                        : dropdownModels[0];

                    var lines = new List<string>
                    {
                        $"支援模型（已安裝 {supportedInstalled.Count} / {OllamaApiDefaults.SupportedModels.Count}）："
                    };
                    foreach (OllamaModelInfo m in supportedInstalled)
                    {
                        lines.Add($"• {m.Name}  ({m.Size / 1_073_741_824.0:0.00} GB, {m.Details?.ParameterSize ?? "?"})");
                    }
                    if (otherInstalled.Count > 0)
                    {
                        lines.Add(string.Empty);
                        lines.Add($"其他已安裝模型（{otherInstalled.Count}）：");
                        foreach (OllamaModelInfo m in otherInstalled)
                        {
                            lines.Add($"• {m.Name}  ({m.Size / 1_073_741_824.0:0.00} GB, {m.Details?.ParameterSize ?? "?"})");
                        }
                    }

                    return string.Join(Environment.NewLine, lines);
                }
                return "未找到任何已安裝模型。";
            }

            if (endpoint.Contains("/api/generate", StringComparison.OrdinalIgnoreCase))
            {
                OllamaGenerateResponse? gen = JsonSerializer.Deserialize<OllamaGenerateResponse>(rawJson, OllamaApiDefaults.JsonOptions);
                if (gen is not null)
                {
                    return gen.Response ?? string.Empty;
                }
            }

            if (endpoint.Contains("/api/chat", StringComparison.OrdinalIgnoreCase))
            {
                OllamaChatResponse? chat = JsonSerializer.Deserialize<OllamaChatResponse>(rawJson, OllamaApiDefaults.JsonOptions);
                if (chat?.Message is not null)
                {
                    return chat.Message.Content;
                }
            }
        }
        catch (Exception ex)
        {
            return $"摘要解析失敗：{ex.Message}";
        }

        return "已收到 JSON 回應，請檢視下方 Raw JSON。";
    }

    private void InitEpsonClientEvents()
    {
        _epsonClient.LogEmitted += AppendLog;
        _epsonClient.ConnectionStateChanged += (connected, info) =>
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => UpdateEpsonUiState(connected, info)));
            }
            else
            {
                UpdateEpsonUiState(connected, info);
            }
        };
        _epsonClient.WorkpieceFed += HandleEpsonWorkpieceFed;
        _epsonClient.TopVisionStateChanged += HandleEpsonTopVisionStateChanged;
        _epsonClient.VisionResultReceived += HandleEpsonVisionResultReceived;
    }

    private void HandleEpsonTopVisionStateChanged(bool enabled)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => HandleEpsonTopVisionStateChanged(enabled)));
            return;
        }

        lblEpsonTopVisionBadge.Text = enabled
            ? "上視覺補償：ON（雙相機全補償）"
            : "上視覺補償：OFF（僅向上相機底面補償）";
        lblEpsonTopVisionBadge.ForeColor = enabled
            ? Color.FromArgb(21, 128, 61)
            : Color.FromArgb(220, 38, 38);
    }

    private void HandleEpsonVisionResultReceived(EpsonVisionResult res)
    {
        if (IsDisposed) return;
        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => HandleEpsonVisionResultReceived(res)));
            return;
        }

        string modeDisplay = res.Mode == "TOP_ON" ? "上視覺 ON" : "上視覺 OFF";
        var item = new ListViewItem(res.Timestamp.ToString("HH:mm:ss"));
        item.SubItems.Add(modeDisplay);
        item.SubItems.Add(res.Workpiece);
        item.SubItems.Add($"{res.InDx:+0.0;-0.0},{res.InDy:+0.0;-0.0},{res.InDu:+0.0;-0.0}°");
        item.SubItems.Add($"{res.PickDx:+0.0;-0.0},{res.PickDy:+0.0;-0.0},{res.PickDu:+0.0;-0.0}°");
        item.SubItems.Add($"{res.FixDx:+0.0;-0.0},{res.FixDy:+0.0;-0.0},{res.FixDu:+0.0;-0.0}°");
        item.SubItems.Add($"{res.ErrDist:0.00}mm / {res.ErrDu:+0.00;-0.00}°");
        item.SubItems.Add(res.Judgment);

        if (res.Judgment == "PASS")
        {
            item.BackColor = Color.FromArgb(220, 252, 231);
            item.ForeColor = Color.FromArgb(21, 128, 61);
        }
        else
        {
            item.BackColor = Color.FromArgb(254, 226, 226);
            item.ForeColor = Color.FromArgb(185, 28, 28);
        }

        lvwEpsonVisionResults.Items.Insert(0, item);
        if (lvwEpsonVisionResults.Items.Count > 50)
        {
            lvwEpsonVisionResults.Items.RemoveAt(lvwEpsonVisionResults.Items.Count - 1);
        }

        AppendLog($"[Epson 視覺結果] {modeDisplay} | {res.Workpiece} | 最終誤差 Dist={res.ErrDist:0.00}mm, dU={res.ErrDu:+0.00;-0.00}° → {res.Judgment}");
    }

    private void UpdateEpsonUiState(bool connected, string info)
    {
        txtEpsonHost.Enabled = !connected;
        nudEpsonPort.Enabled = !connected;
        btnEpsonConnect.Text = connected ? "斷開 Epson 連線" : "連線 Epson RC+ 7.0";
        btnEpsonConnect.BackColor = connected
            ? Color.FromArgb(220, 38, 38)
            : Color.FromArgb(37, 99, 235);

        lblEpsonStatus.Text = connected
            ? $"狀態：已連線 — {info}"
            : "狀態：尚未連線（請於 RC+ 7.0 執行 main）";
        lblEpsonStatus.ForeColor = connected
            ? Color.FromArgb(21, 128, 61)
            : Color.FromArgb(100, 116, 139);

        btnEpsonYellowLeft.Enabled = connected;
        btnEpsonYellowRight.Enabled = connected;
        btnEpsonSilverLeft.Enabled = connected;
        btnEpsonSilverRight.Enabled = connected;
        btnEpsonFeedAll.Enabled = connected;
        btnEpsonHome.Enabled = connected;
        btnEpsonVisOn.Enabled = connected;
        btnEpsonVisOff.Enabled = connected;
        btnEpsonVisCompare.Enabled = connected;
    }

    private async void BtnEpsonConnect_Click(object? sender, EventArgs e)
    {
        if (_epsonClient.IsConnected)
        {
            _epsonClient.Disconnect();
            return;
        }

        btnEpsonConnect.Enabled = false;
        lblEpsonStatus.Text = "狀態：連線中…";
        try
        {
            await _epsonClient.ConnectAsync(txtEpsonHost.Text, (int)nudEpsonPort.Value);
        }
        catch (Exception ex)
        {
            AppendLog($"[Epson 錯誤] 連線失敗：{ex.Message}");
            MessageBox.Show(
                $"無法連線至 Epson RC+ 7.0 ({txtEpsonHost.Text}:{(int)nudEpsonPort.Value})：\n{ex.Message}\n\n請確認已在 Epson RC+ 7.0 開啟 MechatronicsC3_C4 並執行 main。",
                "Epson 連線失敗",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            UpdateEpsonUiState(false, "尚未連線");
        }
        finally
        {
            btnEpsonConnect.Enabled = true;
        }
    }

    private async Task SendEpsonCommandAsync(string cmd)
    {
        if (!_epsonClient.IsConnected)
        {
            return;
        }

        try
        {
            await _epsonClient.SendCommandAsync(cmd);
        }
        catch (Exception ex)
        {
            AppendLog($"[Epson 錯誤] 發送指令 {cmd} 失敗：{ex.Message}");
        }
    }

    /// <summary>
    /// 當 Epson RC+ 7.0 完成抓取並將工件放入機丙第三題入料倉時呼叫：
    /// 1. 立即同步工件至 3D 數位孿生入料槽。
    /// 2. 若勾選自動續動，自動觸發 C# PLC 自動控制與 Web3D 數位孿生繼續加工。
    /// </summary>
    private void HandleEpsonWorkpieceFed(string material, string notchSide, string token)
    {
        if (IsDisposed)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => HandleEpsonWorkpieceFed(material, notchSide, token)));
            return;
        }

        _visionFeedSeq++;
        _visionFeedMaterial = material;
        _visionFeedNotchSide = notchSide;

        // 同步將真實凹槽方向排入模擬 PLC 佇列，確保推料感測 s1 (k=2 左 / k=1 右) 與 Epson 夾放方向完全一致
        if (_plcClient is Fx3uSimulatorClient simPlc)
        {
            simPlc.EnqueueWorkpieceDirection(notchSide);
        }

        string matText = material == "plastic" ? "黃色塑膠" : "銀色金屬";
        string notchText = notchSide == "right" ? "凹槽朝右" : "凹槽朝左";
        lblEpsonLastFed.Text = $"專案位置：C:\\EpsonRC70\\projects\\MechatronicsC3_C4\\MechatronicsC3_C4.sprj｜最近入料：#{_visionFeedSeq} {matText}（{notchText}）[{token}]";
        AppendLog($"[Epson 入料 #{_visionFeedSeq}] C4 已將 {matText}（{notchText}）放入機丙三入料倉。");

        if (chkEpsonAutoContinue.Checked)
        {
            _autoTriggerSeq++;
            _ = TriggerDigitalTwinContinueAfterFeedAsync();
        }

        BroadcastDigitalTwinState();
    }

    private async Task TriggerDigitalTwinContinueAfterFeedAsync()
    {
        if (_plcClient is not { IsConnected: true })
        {
            AppendLog("[數位孿生續動] 已通知 3D 數位孿生入料並續動（目前尚未連線至實體/模擬 PLC）。");
            return;
        }

        try
        {
            if (!_autoControlEnabled)
            {
                _mech03Controller.Reset();
                _softStartResetPendingPulse = false;
                _lastLoggedAutoState = null;
                _autoControlEnabled = true;
                rdoSoftwarePanel.Checked = true;
                btnToggleAuto.Text = "停止自動控制";
                btnToggleAuto.BackColor = Color.FromArgb(220, 38, 38);
                UpdateManualYButtonsEnabled();
                if (!chkAutoPoll.Checked)
                {
                    chkAutoPoll.Checked = true;
                }
                pollTimer.Start();
                await PollOnceAsync();
            }

            rdoSoftwarePanel.Checked = true;
            if (_mech03Controller.CurrentState == MachineState.Step01_Standby)
            {
                rdoCos1Work.Checked = true;
                _softStartResetPendingPulse = true;
                AppendLog("[數位孿生續動] 入料倉已有工件，自動切換工作模式並觸發 ST/RST 繼續加工！");
                await PollOnceAsync();
            }
            else if (!Mech03Controller.IsAtMechanicalOrigin(_currentXStates))
            {
                rdoCos1Homing.Checked = true;
                _softStartResetPendingPulse = true;
                AppendLog("[數位孿生續動] 機台尚未回原點，自動觸發復歸 (COS1=OFF + ST/RST)。");
                await PollOnceAsync();
            }
        }
        catch (Exception ex)
        {
            AppendLog($"[數位孿生續動錯誤] {ex.Message}");
        }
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
                var simClient = new Fx3uSimulatorClient(enablePhysicsSimulation: true)
                {
                    SimulationSpeed = (double)nudSimSpeed.Value
                };
                client = simClient;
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
        BroadcastDigitalTwinState();
    }

    private void UpdateConnectionUiState(bool connected)
    {
        rdoSerialMode.Enabled = !connected;
        rdoSimulatorMode.Enabled = !connected;
        cboPorts.Enabled = !connected && rdoSerialMode.Checked;
        btnRefreshPorts.Enabled = !connected && rdoSerialMode.Checked;
        btnReadOnce.Enabled = connected;
        btnToggleAuto.Enabled = connected && !_isPusherTestRunning;
        btnTestPusherDirection.Enabled = connected && !_autoControlEnabled && !_isPusherTestRunning;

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
        bool allowManual = _plcClient is { IsConnected: true } && !_autoControlEnabled && !_isPusherTestRunning;
        foreach (var btn in _yButtons)
        {
            btn.Enabled = allowManual;
        }
        btnToggleAuto.Enabled = _plcClient is { IsConnected: true } && !_isPusherTestRunning;
        btnTestPusherDirection.Enabled = _plcClient is { IsConnected: true } && !_autoControlEnabled && !_isPusherTestRunning;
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

        if (_sourceTraceForm is { IsDisposed: false })
        {
            string stepCode = _autoControlEnabled && _lastAutoSnapshot is not null
                ? _lastAutoSnapshot.SfcStepCode
                : "INIT";
            string? msg = _autoControlEnabled ? _lastAutoSnapshot?.StatusMessage : "尚未啟動自動控制";
            _sourceTraceForm.UpdateStep(stepCode, msg);
        }
    }

    private void BtnOpenSourceWindow_Click(object? sender, EventArgs e)
    {
        if (_sourceTraceForm is null || _sourceTraceForm.IsDisposed)
        {
            _sourceTraceForm = new SourceCodeTraceForm();
            _sourceTraceForm.Show(this);
        }
        else
        {
            if (_sourceTraceForm.WindowState == FormWindowState.Minimized)
            {
                _sourceTraceForm.WindowState = FormWindowState.Normal;
            }
            _sourceTraceForm.BringToFront();
            _sourceTraceForm.Focus();
        }

        string stepCode = _autoControlEnabled && _lastAutoSnapshot is not null
            ? _lastAutoSnapshot.SfcStepCode
            : "INIT";
        string? msg = _autoControlEnabled ? _lastAutoSnapshot?.StatusMessage : "尚未啟動自動控制";
        _sourceTraceForm.UpdateStep(stepCode, msg);
    }

    // ===== Step 3 3D 數位孿生伺服器整合 =====

    private void EnsureDigitalTwinServerStarted()
    {
        if (_digitalTwinServer is null)
        {
            int httpPort = (int)nudWebHttpPort.Value;
            int? httpsPort = chkWebEnableHttps.Checked ? (int)nudWebHttpsPort.Value : null;
            bool listenLan = chkWebListenLan.Checked;

            _digitalTwinServer = new DigitalTwinServer(
                port: httpPort,
                webRootDirectory: null,
                httpsPort: httpsPort,
                listenOnAnyIp: listenLan);
            _digitalTwinServer.LogEmitted += AppendLog;
            _digitalTwinServer.VisionCommandReceived += OnVisionCommandReceived;
            _digitalTwinServer.AvailablePortsProvider = Fx3uSerialClient.GetAvailablePorts;
            _digitalTwinServer.RemoteControlHandler = HandleRemoteControlAsync;
        }

        if (!_digitalTwinServer.IsRunning)
        {
            _digitalTwinServer.Start();
            btnOpenDigitalTwin.BackColor = Color.FromArgb(15, 118, 110);
            BroadcastDigitalTwinState();
        }

        UpdateWebServerTabUi();
    }

    private void BtnWebServerToggle_Click(object? sender, EventArgs e)
    {
        if (_digitalTwinServer is { IsRunning: true })
        {
            StopAndDisposeDigitalTwinServer();
            btnOpenDigitalTwin.BackColor = Color.FromArgb(14, 116, 144);
            UpdateWebServerTabUi();
            return;
        }

        try
        {
            if (chkWebEnableHttps.Checked && nudWebHttpPort.Value == nudWebHttpsPort.Value)
            {
                MessageBox.Show("HTTP 與 HTTPS 連接埠號不可相同，請修改後再啟動。", "設定錯誤", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 停止舊實例以套用最新埠號與網路設定
            StopAndDisposeDigitalTwinServer();
            EnsureDigitalTwinServerStarted();
        }
        catch (Exception ex)
        {
            StopAndDisposeDigitalTwinServer();
            UpdateWebServerTabUi();
            AppendLog($"[錯誤] 啟動 Web Server 失敗：{ex.Message}");
            MessageBox.Show($"無法啟動 Web Server：\n{ex.Message}", "Web Server 錯誤", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void BtnWebOpenSelectedUrl_Click(object? sender, EventArgs e)
    {
        string? url = lstWebServerUrls.SelectedItem as string;
        if (string.IsNullOrWhiteSpace(url))
        {
            if (lstWebServerUrls.Items.Count > 0)
            {
                url = lstWebServerUrls.Items[0]?.ToString();
            }
            else
            {
                MessageBox.Show("請先啟動 Web Server。", "尚未啟動", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
        }

        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            AppendLog($"[錯誤] 無法開啟網址 {url}：{ex.Message}");
        }
    }

    private void BtnWebCopySelectedUrl_Click(object? sender, EventArgs e)
    {
        string? url = lstWebServerUrls.SelectedItem as string
                      ?? (lstWebServerUrls.Items.Count > 0 ? lstWebServerUrls.Items[0]?.ToString() : null);

        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        Clipboard.SetText(url);
        AppendLog($"[Web Server] 已複製網址：{url}");
    }

    private void UpdateWebServerTabUi()
    {
        bool running = _digitalTwinServer is { IsRunning: true };

        nudWebHttpPort.Enabled = !running;
        chkWebEnableHttps.Enabled = !running;
        nudWebHttpsPort.Enabled = !running && chkWebEnableHttps.Checked;
        chkWebListenLan.Enabled = !running;

        btnWebServerToggle.Text = running ? "⏹ 停止 Web Server" : "▶ 啟動 Web Server (HTTPS)";
        btnWebServerToggle.BackColor = running
            ? Color.FromArgb(220, 38, 38)
            : Color.FromArgb(22, 163, 74);

        if (running && _digitalTwinServer is not null)
        {
            string httpsDesc = _digitalTwinServer.IsHttpsEnabled
                ? $"HTTPS:{_digitalTwinServer.HttpsPort}"
                : "HTTPS 關閉";
            string scopeDesc = _digitalTwinServer.ListenOnAnyIp ? "區網 0.0.0.0" : "僅本機";
            lblWebServerStatus.Text = $"狀態：運行中（HTTP:{_digitalTwinServer.Port} / {httpsDesc} / {scopeDesc} / WS 連線數：{_digitalTwinServer.ConnectedWebSocketCount}）";
            lblWebServerStatus.ForeColor = Color.FromArgb(21, 128, 61);

            IReadOnlyList<string> urls = _digitalTwinServer.GetAccessibleUrls();
            if (lstWebServerUrls.Items.Count != urls.Count)
            {
                lstWebServerUrls.Items.Clear();
                foreach (string u in urls)
                {
                    lstWebServerUrls.Items.Add(u);
                }
                if (lstWebServerUrls.Items.Count > 0)
                {
                    lstWebServerUrls.SelectedIndex = 0;
                }
            }
        }
        else
        {
            lblWebServerStatus.Text = "狀態：尚未啟動";
            lblWebServerStatus.ForeColor = Color.FromArgb(100, 116, 139);
            lstWebServerUrls.Items.Clear();
        }
    }

    private void BtnOpenDigitalTwin_Click(object? sender, EventArgs e)
    {
        try
        {
            EnsureDigitalTwinServerStarted();

            Process.Start(new ProcessStartInfo(_digitalTwinServer!.BaseUrl)
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            AppendLog($"[錯誤] 啟動或開啟 3D 數位孿生失敗：{ex.Message}");
            MessageBox.Show(
                $"無法啟動或開啟 3D 數位孿生：\n{ex.Message}\n\n若連接埠 5088 已被佔用，請關閉佔用該埠的程式後重試。",
                "3D 數位孿生錯誤",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private void BtnOpenVision_Click(object? sender, EventArgs e)
    {
        try
        {
            EnsureDigitalTwinServerStarted();

            string visionUrl = $"{_digitalTwinServer!.BaseUrl}vision.html";
            Process.Start(new ProcessStartInfo(visionUrl)
            {
                UseShellExecute = true
            });
            AppendLog($"[視覺辨識] 已開啟 Teachable Machine 視覺鏡頭畫面：{visionUrl}");
        }
        catch (Exception ex)
        {
            AppendLog($"[錯誤] 開啟視覺辨識畫面失敗：{ex.Message}");
            MessageBox.Show(
                $"無法開啟視覺辨識畫面：\n{ex.Message}",
                "視覺辨識錯誤",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private void TriggerLocalVisionTest(string label)
    {
        string normalized = DigitalTwinStateDto.NormalizeVisionLabel(label);
        bool addWorkpiece = normalized is "Yellow" or "Silver";
        string? material = normalized switch
        {
            "Yellow" => "plastic",
            "Silver" => "metal",
            _ => null
        };
        string? notchSide = addWorkpiece
            ? (Random.Shared.Next(2) == 0 ? "left" : "right")
            : null;

        OnVisionCommandReceived(new VisionCommandDto
        {
            Enabled = true,
            Label = normalized,
            Confidence = 1.0,
            AddWorkpiece = addWorkpiece,
            Material = material,
            NotchSide = notchSide
        });
    }

    private void ReleaseLocalVisionControl()
    {
        OnVisionCommandReceived(new VisionCommandDto
        {
            Enabled = false,
            Label = "NULL",
            Confidence = 0,
            AddWorkpiece = false
        });
    }

    private void UpdateVisionTabUi()
    {
        lblVisionControlState.Text = _visionControlActive
            ? "視覺燈號控制：啟用中（即時覆寫 PLC 三色燈）"
            : "視覺燈號控制：未啟用（由 PLC / SFC 控制）";
        lblVisionControlState.ForeColor = _visionControlActive
            ? Color.FromArgb(21, 128, 61)
            : Color.FromArgb(100, 116, 139);

        string lampHint = _visionLabel switch
        {
            "Yellow" => "Yellow（亮黃燈 Y16）",
            "Silver" => "Silver（亮紅燈 Y15）",
            _ => "NULL（不亮燈）"
        };
        lblVisionCurrentLabel.Text = $"目前辨識結果：{lampHint}";
        lblVisionCurrentLabel.ForeColor = _visionLabel switch
        {
            "Yellow" => Color.FromArgb(180, 83, 9),
            "Silver" => Color.FromArgb(220, 38, 38),
            _ => Color.FromArgb(15, 23, 42)
        };

        lblVisionConfidence.Text = $"辨識信心度：{_visionConfidence:P0}";
        lblVisionFeedCount.Text = $"視覺累計入料件數：{_visionFeedSeq} 件";
    }

    private DigitalTwinStateDto BuildDigitalTwinStateDto()
    {
        bool connected = _plcClient is { IsConnected: true };
        string connectionInfo = connected && _plcClient is not null ? _plcClient.ConnectionInfo : "尚未連線";
        Mech03Snapshot? snapshot = _autoControlEnabled ? _lastAutoSnapshot : null;

        string sfcStepCode = snapshot is not null
            ? snapshot.SfcStepCode
            : connected
                ? "MANUAL"
                : "IDLE";

        string stateName = snapshot is not null
            ? snapshot.StateDisplayName
            : connected
                ? "手動 I/O 監控模式"
                : "尚未連線";

        string statusMessage = snapshot is not null
            ? snapshot.StatusMessage
            : connected
                ? $"已連線至 {connectionInfo}（手動監控中）"
                : "尚未連線至 PLC";

        WorkSubMode subMode = snapshot?.ActiveWorkSubMode ?? _lastPanelInputs.WorkSubMode;

        return new DigitalTwinStateDto
        {
            Timestamp = DateTimeOffset.Now.ToString("O"),
            Connected = connected,
            ConnectionInfo = connectionInfo,
            AutoControlEnabled = _autoControlEnabled,
            X = (bool[])_currentXStates.Clone(),
            Y = (bool[])_currentYStates.Clone(),
            SfcStepCode = sfcStepCode,
            StateName = stateName,
            StatusMessage = statusMessage,
            WorkSubMode = Mech03Controller.GetSubModeName(subMode),
            CompletedCycles = snapshot?.CompletedCycles ?? 0,
            TargetCycles = snapshot?.TargetCycles ?? 1,
            DirectionPulseK = snapshot?.DirectionPulseK ?? 0,
            PickDirectionPlus90 = snapshot?.PickDirectionPlus90,
            IsAtOrigin = snapshot?.IsAtOrigin ?? Mech03Controller.IsAtMechanicalOrigin(_currentXStates),
            VisionEnabled = _visionControlActive,
            VisionLabel = _visionLabel,
            VisionConfidence = _visionConfidence,
            VisionFeedSeq = _visionFeedSeq,
            VisionFeedMaterial = _visionFeedMaterial,
            VisionFeedNotchSide = _visionFeedNotchSide,
            IsSimulator = _plcClient is Fx3uSimulatorClient,
            SoftEmsActive = chkSoftEms.Checked,
            MainMode = rdoCos1Work.Checked ? "work" : "homing",
            AutoTriggerSeq = _autoTriggerSeq
        };
    }

    private Task<RemoteControlResultDto> HandleRemoteControlAsync(RemoteControlCommandDto cmd)
    {
        if (IsDisposed)
        {
            return Task.FromResult(RemoteControlResultDto.Fail("主視窗已關閉。"));
        }

        var tcs = new TaskCompletionSource<RemoteControlResultDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        BeginInvoke(new Action(async () =>
        {
            try
            {
                RemoteControlResultDto result = await ExecuteRemoteControlOnUiAsync(cmd);
                tcs.TrySetResult(result);
            }
            catch (Exception ex)
            {
                tcs.TrySetResult(RemoteControlResultDto.Fail(ex.Message));
            }
        }));

        return tcs.Task;
    }

    private async Task<RemoteControlResultDto> ExecuteRemoteControlOnUiAsync(RemoteControlCommandDto cmd)
    {
        string action = (cmd.Action ?? string.Empty).Trim().ToLowerInvariant();

        switch (action)
        {
            case "connect":
            {
                if (_plcClient is { IsConnected: true })
                {
                    return RemoteControlResultDto.Success($"已連線至 {_plcClient.ConnectionInfo}");
                }

                bool useSimulator = string.Equals(cmd.Mode, "simulator", StringComparison.OrdinalIgnoreCase);
                rdoSimulatorMode.Checked = useSimulator;
                rdoSerialMode.Checked = !useSimulator;

                IFx3uPlcClient client;
                string portName = string.Empty;

                if (!useSimulator)
                {
                    RefreshAvailablePorts();
                    if (!string.IsNullOrWhiteSpace(cmd.PortName))
                    {
                        portName = cmd.PortName.Trim();
                        int idx = cboPorts.Items.IndexOf(portName);
                        if (idx >= 0)
                        {
                            cboPorts.SelectedIndex = idx;
                        }
                    }
                    else if (cboPorts.SelectedItem is string selected && !string.IsNullOrWhiteSpace(selected))
                    {
                        portName = selected;
                    }

                    if (string.IsNullOrWhiteSpace(portName))
                    {
                        return RemoteControlResultDto.Fail("未偵測到可用的 COM Port，請選擇序列埠或改用模擬器模式。");
                    }

                    client = new Fx3uSerialClient();
                }
                else
                {
                    client = new Fx3uSimulatorClient(enablePhysicsSimulation: true)
                    {
                        SimulationSpeed = (double)nudSimSpeed.Value
                    };
                }

                try
                {
                    client.RawLogEmitted += OnPlcRawLogEmitted;
                    client.Connect(portName);
                    _plcClient = client;
                    UpdateConnectionUiState(true);
                    await PollOnceAsync();
                    if (chkAutoPoll.Checked)
                    {
                        pollTimer.Start();
                    }
                    AppendLog($"[Web 遠端] 已連線至 {_plcClient.ConnectionInfo}");
                    return RemoteControlResultDto.Success($"已連線至 {_plcClient.ConnectionInfo}");
                }
                catch (Exception ex)
                {
                    AppendLog($"[Web 遠端錯誤] 連線失敗：{ex.Message}");
                    DisconnectPlc();
                    return RemoteControlResultDto.Fail($"連線失敗：{ex.Message}");
                }
            }

            case "disconnect":
            {
                if (_plcClient is { IsConnected: true })
                {
                    DisconnectPlc();
                    AppendLog("[Web 遠端] 已斷開 PLC 連線。");
                }
                return RemoteControlResultDto.Success("已斷開連線");
            }

            case "autostart":
            {
                if (_plcClient is not { IsConnected: true })
                {
                    return RemoteControlResultDto.Fail("請先連線 PLC 再啟動自動控制。");
                }

                if (!_autoControlEnabled)
                {
                    _mech03Controller.Reset();
                    _softStartResetPendingPulse = false;
                    _lastLoggedAutoState = null;
                    _autoControlEnabled = true;
                    rdoSoftwarePanel.Checked = true;
                    btnToggleAuto.Text = "停止自動控制";
                    btnToggleAuto.BackColor = Color.FromArgb(220, 38, 38);
                    UpdateManualYButtonsEnabled();
                    if (!chkAutoPoll.Checked)
                    {
                        chkAutoPoll.Checked = true;
                    }
                    pollTimer.Start();
                    AppendLog("[Web 遠端] 已啟動自動控制 (Step 2)。");
                    await PollOnceAsync();
                }
                return RemoteControlResultDto.Success("已啟動自動控制");
            }

            case "autostop":
            {
                if (_autoControlEnabled)
                {
                    StopAutoControl(logReason: true);
                    AppendLog("[Web 遠端] 已停止自動控制。");
                }
                return RemoteControlResultDto.Success("已停止自動控制");
            }

            case "panelmode":
            {
                rdoSoftwarePanel.Checked = true;
                if (string.Equals(cmd.MainMode, "work", StringComparison.OrdinalIgnoreCase))
                {
                    rdoCos1Work.Checked = true;
                }
                else if (string.Equals(cmd.MainMode, "homing", StringComparison.OrdinalIgnoreCase))
                {
                    rdoCos1Homing.Checked = true;
                }

                if (string.Equals(cmd.SubMode, "continuous", StringComparison.OrdinalIgnoreCase))
                {
                    rdoCos2Continuous.Checked = true;
                }
                else if (string.Equals(cmd.SubMode, "tuning", StringComparison.OrdinalIgnoreCase))
                {
                    rdoCos2Tuning.Checked = true;
                }
                else if (string.Equals(cmd.SubMode, "single", StringComparison.OrdinalIgnoreCase))
                {
                    rdoCos2Single.Checked = true;
                }

                BroadcastDigitalTwinState();
                return RemoteControlResultDto.Success("已更新模式設定");
            }

            case "startpulse":
            {
                if (_plcClient is not { IsConnected: true })
                {
                    return RemoteControlResultDto.Fail("尚未連線至 PLC。");
                }

                if (!_autoControlEnabled)
                {
                    return RemoteControlResultDto.Fail("請先點選「啟動自動控制」後再按 ST/RST。");
                }

                rdoSoftwarePanel.Checked = true;
                _softStartResetPendingPulse = true;
                AppendLog("[Web 遠端] 觸發 ST/RST 啟動／復歸脈衝。");
                await PollOnceAsync();
                return RemoteControlResultDto.Success("已觸發啟動／復歸 (ST/RST)");
            }

            case "ems":
            {
                rdoSoftwarePanel.Checked = true;
                bool targetEms = cmd.Value ?? !chkSoftEms.Checked;
                chkSoftEms.Checked = targetEms;
                AppendLog(targetEms ? "[Web 遠端] 已觸發緊急停止 (EMS)！" : "[Web 遠端] 已解除緊急停止 (EMS)。");
                BroadcastDigitalTwinState();
                return RemoteControlResultDto.Success(targetEms ? "已觸發緊急停止" : "已解除緊急停止");
            }

            case "forcey":
            {
                if (_plcClient is not { IsConnected: true })
                {
                    return RemoteControlResultDto.Fail("尚未連線至 PLC。");
                }

                if (_autoControlEnabled)
                {
                    return RemoteControlResultDto.Fail("自動控制啟用中，請先停止自動控制再手動強制 Y 輸出。");
                }

                if (cmd.PointIndex is not int idx || idx is < 0 or >= Fx3uProtocol.PointCount)
                {
                    return RemoteControlResultDto.Fail("無效的 Y 點位索引 (須為 0~15)。");
                }

                bool targetOn = cmd.Value ?? !_currentYStates[idx];
                string yName = Fx3uProtocol.GetPointName('Y', idx);
                bool ack = await _plcClient.ForceYAsync(idx, targetOn);
                if (!ack)
                {
                    return RemoteControlResultDto.Fail($"強制 {yName} 未收到 PLC ACK 回應。");
                }

                bool[] latestY = await _plcClient.ReadY0ToY17Async();
                Array.Copy(latestY, _currentYStates, Fx3uProtocol.PointCount);
                ApplyYStatesToUi(_currentYStates);
                BroadcastDigitalTwinState();
                AppendLog($"[Web 遠端] 已強制 {yName} {(targetOn ? "ON" : "OFF")}。");
                return RemoteControlResultDto.Success($"{yName} 已切換為 {(targetOn ? "ON" : "OFF")}");
            }

            case "togglesimx":
            {
                if (_plcClient is not Fx3uSimulatorClient simulator || !simulator.IsConnected)
                {
                    return RemoteControlResultDto.Fail("僅「模擬器模式」支援從畫面切換 X 輸入。");
                }

                if (cmd.PointIndex is not int idx || idx is < 0 or >= Fx3uProtocol.PointCount)
                {
                    return RemoteControlResultDto.Fail("無效的 X 點位索引 (須為 0~15)。");
                }

                simulator.ToggleSimulatedX(idx);
                await PollOnceAsync();
                string xName = Fx3uProtocol.GetPointName('X', idx);
                return RemoteControlResultDto.Success($"已切換模擬輸入 {xName}");
            }

            default:
                return RemoteControlResultDto.Fail($"不支援的控制指令：{cmd.Action}");
        }
    }

    private void OnVisionCommandReceived(VisionCommandDto cmd)
    {
        if (IsDisposed)
        {
            return;
        }

        if (InvokeRequired)
        {
            BeginInvoke(new Action(() => OnVisionCommandReceived(cmd)));
            return;
        }

        string nextLabel = DigitalTwinStateDto.NormalizeVisionLabel(cmd.Label);
        bool stateChanged = _visionControlActive != cmd.Enabled || _visionLabel != nextLabel;

        _visionControlActive = cmd.Enabled;
        _visionLabel = nextLabel;
        _visionConfidence = cmd.Confidence;

        if (cmd.AddWorkpiece)
        {
            _visionFeedSeq++;
            _visionFeedMaterial = string.Equals(cmd.Material, "plastic", StringComparison.OrdinalIgnoreCase)
                ? "plastic"
                : "metal";
            _visionFeedNotchSide = string.Equals(cmd.NotchSide, "right", StringComparison.OrdinalIgnoreCase)
                ? "right"
                : "left";

            if (_plcClient is Fx3uSimulatorClient simPlc)
            {
                simPlc.EnqueueWorkpieceDirection(_visionFeedNotchSide);
            }

            string matText = _visionFeedMaterial == "plastic" ? "黃色塑膠" : "銀色金屬";
            string notchText = _visionFeedNotchSide == "right" ? "右" : "左";
            AppendLog($"[視覺入料 #{_visionFeedSeq}] 辨識為 {nextLabel}（{cmd.Confidence:P0}），已加入{matText}工件至入料槽（凹槽：{notchText}）。");
        }
        else if (stateChanged)
        {
            if (!_visionControlActive)
            {
                AppendLog("[視覺辨識] 已關閉視覺燈號控制，燈塔交還 PLC／SFC。");
            }
            else
            {
                string lampText = nextLabel switch
                {
                    "Yellow" => "亮黃燈 (Y16)",
                    "Silver" => "亮紅燈 (Y15)",
                    _ => "不亮燈"
                };
                AppendLog($"[視覺辨識] 狀態：{nextLabel}（{cmd.Confidence:P0}）→ {lampText}");
            }
        }

        UpdateVisionTabUi();

        if (_visionControlActive)
        {
            _ = ApplyVisionLampsToPlcAsync();
        }
        else
        {
            BroadcastDigitalTwinState();
        }
    }

    private async Task ApplyVisionLampsToPlcAsync()
    {
        if (!_visionControlActive || _plcClient is not { IsConnected: true } || _isPollingBusy)
        {
            BroadcastDigitalTwinState();
            return;
        }

        _isPollingBusy = true;
        try
        {
            bool[] desiredLamps = (bool[])_currentYStates.Clone();
            DigitalTwinStateDto.ApplyVisionLampOverride(desiredLamps, _visionLabel);

            int[] lampIndices =
            [
                Mech03IoMap.Y15_RedLamp_RL,
                Mech03IoMap.Y16_YellowLamp_YL,
                Mech03IoMap.Y17_GreenLamp_GL
            ];

            bool anyChanged = false;
            foreach (int idx in lampIndices)
            {
                if (desiredLamps[idx] != _currentYStates[idx])
                {
                    bool ack = await _plcClient.ForceYAsync(idx, desiredLamps[idx]);
                    if (ack)
                    {
                        _currentYStates[idx] = desiredLamps[idx];
                        anyChanged = true;
                    }
                }
            }

            if (anyChanged)
            {
                ApplyYStatesToUi(_currentYStates);
            }

            BroadcastDigitalTwinState();
        }
        catch (Exception ex)
        {
            AppendLog($"[視覺錯誤] 同步 PLC 燈號失敗：{ex.Message}");
        }
        finally
        {
            _isPollingBusy = false;
        }
    }

    private void BroadcastDigitalTwinState()
    {
        if (_digitalTwinServer is not { IsRunning: true })
        {
            return;
        }

        _digitalTwinServer.BroadcastState(BuildDigitalTwinStateDto());
    }

    private void StopAndDisposeDigitalTwinServer()
    {
        if (_digitalTwinServer is null)
        {
            return;
        }

        _digitalTwinServer.LogEmitted -= AppendLog;
        _digitalTwinServer.VisionCommandReceived -= OnVisionCommandReceived;
        _digitalTwinServer.AvailablePortsProvider = null;
        _digitalTwinServer.RemoteControlHandler = null;
        try
        {
            _digitalTwinServer.Stop();
        }
        catch
        {
            // 忽略關閉時的例外
        }
        finally
        {
            _digitalTwinServer.Dispose();
            _digitalTwinServer = null;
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
        BroadcastDigitalTwinState();

        if (logReason)
        {
            AppendLog("[自動控制] 已停止機丙第三題狀態機控制。");
        }
    }

    private async void BtnTestPusherDirection_Click(object? sender, EventArgs e)
    {
        if (_plcClient is not { IsConnected: true } || _autoControlEnabled || _isPusherTestRunning)
        {
            return;
        }

        _isPusherTestRunning = true;
        bool wasPolling = pollTimer.Enabled;
        pollTimer.Stop();
        UpdateManualYButtonsEnabled();
        btnTestPusherDirection.Text = "專測執行中...";

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var timeline = new List<string>();
        int scanCount = 0;
        int riseCount = 0;
        bool reachedFront = false;

        try
        {
            // 等待任何進行中的輪詢結束
            while (_isPollingBusy)
            {
                await Task.Delay(10);
            }

            lblCurrentStateValue.Text = "推料開口專測中（高速掃描 X10）";
            lblCurrentStateValue.ForeColor = Color.FromArgb(234, 88, 12);
            lblStatusDetail.Text = "正在啟動推料缸 (Y0 ON) 並以序列埠最高速連續取樣 X10 (s1)...";
            AppendLog("========== 【開始推料與開口方向專測】 ==========");

            // 讀取初始 X 狀態
            bool[] initX = await _plcClient.ReadX0ToX17Async();
            Array.Copy(initX, _currentXStates, Fx3uProtocol.PointCount);
            ApplyXStatesToUi(_currentXStates);

            bool prevX10 = initX[Mech03IoMap.X10_PartDirSensor_s1];
            if (prevX10)
            {
                riseCount = 1;
                timeline.Add("+0ms [初始即為1 第1次]");
            }

            // 啟動推料缸伸出 Y0 ON
            await _plcClient.ForceYAsync(Mech03IoMap.Y0_PusherExtend_A, true);
            _currentYStates[Mech03IoMap.Y0_PusherExtend_A] = true;
            ApplyYStatesToUi(_currentYStates);
            BroadcastDigitalTwinState();
            sw.Restart();

            const int maxPushTimeoutMs = 6000;
            const int postFrontExtraMs = 120;
            long? frontReachedMs = null;

            // 無 Timer 延遲極速連續讀取 X0~X17，完整捕捉 X10 上升緣/下降緣
            while (sw.ElapsedMilliseconds < maxPushTimeoutMs && _plcClient is { IsConnected: true })
            {
                bool[] x = await _plcClient.ReadX0ToX17Async();
                scanCount++;
                long elapsedMs = sw.ElapsedMilliseconds;

                bool curX10 = x[Mech03IoMap.X10_PartDirSensor_s1];
                if (curX10 != prevX10)
                {
                    if (curX10)
                    {
                        riseCount++;
                        timeline.Add($"+{elapsedMs}ms [0→1 第{riseCount}次]");
                    }
                    else
                    {
                        timeline.Add($"+{elapsedMs}ms [1→0]");
                    }
                    prevX10 = curX10;
                }

                Array.Copy(x, _currentXStates, Fx3uProtocol.PointCount);
                ApplyXStatesToUi(_currentXStates);
                BroadcastDigitalTwinState();

                if (x[Mech03IoMap.X0_PusherFront_a1])
                {
                    reachedFront = true;
                    frontReachedMs ??= elapsedMs;
                    if (elapsedMs - frontReachedMs.Value >= postFrontExtraMs)
                    {
                        break;
                    }
                }
            }

            long totalPushMs = sw.ElapsedMilliseconds;
            double avgScanMs = scanCount > 0 ? (double)totalPushMs / scanCount : 0;
            string timelineText = timeline.Count > 0 ? string.Join(" -> ", timeline) : "全程 X10 皆為 0 (無觸發)";
            string verdict = riseCount >= 2
                ? "開口朝右（偵測 >= 2 次，凹槽側 → -90° / Y4）"
                : riseCount == 1
                    ? "開口朝左（偵測 1 次，實體面 → +90° / Y3）"
                    : "未偵測到 X10 觸發（0 次，預設朝左 +90°；請確認料件與感測器）";

            AppendLog($"[專測統計] 到位={(reachedFront ? "是(X0=ON)" : "逾時未到位")} | 耗時 {totalPushMs} ms | 共掃描 {scanCount} 次 (平均 {avgScanMs:F1} ms/次)");
            AppendLog($"[專測歷程] X10 變化：{timelineText}");
            AppendLog($"★【專測判定】X10 上升緣 = {riseCount} 次 → {verdict}");
            AppendLog("==================================================");

            lblDirectionInfo.Text = riseCount >= 2
                ? $"專測：開口朝右 ({riseCount}次)"
                : $"專測：開口朝左 ({riseCount}次)";
            lblStatusDetail.Text = $"專測判定：X10 觸發 {riseCount} 次（{avgScanMs:F0}ms/次）→ 旋轉缸轉向中...";

            // 依判別結果驅動旋轉缸跟著動作：朝左 -> +90° (Y3 ON, Y4 OFF, 等 X3)；朝右 -> -90° (Y3 OFF, Y4 ON, 等 X4)
            bool pickPlus90 = riseCount < 2;
            await _plcClient.ForceYAsync(Mech03IoMap.Y3_RotaryPlus90_B1, pickPlus90);
            await _plcClient.ForceYAsync(Mech03IoMap.Y4_RotaryMinus90_B2, !pickPlus90);
            _currentYStates[Mech03IoMap.Y3_RotaryPlus90_B1] = pickPlus90;
            _currentYStates[Mech03IoMap.Y4_RotaryMinus90_B2] = !pickPlus90;
            ApplyYStatesToUi(_currentYStates);
            BroadcastDigitalTwinState();

            string targetAngleText = pickPlus90 ? "+90° (Y3 ON / 等 X3 b1)" : "-90° (Y4 ON / 等 X4 b2)";
            AppendLog($"[專測旋轉] 驅動旋轉缸轉至 {targetAngleText}...");

            var rotSw = System.Diagnostics.Stopwatch.StartNew();
            bool rotReached = false;
            const int rotaryTimeoutMs = 3000;
            while (rotSw.ElapsedMilliseconds < rotaryTimeoutMs && _plcClient is { IsConnected: true })
            {
                bool[] x = await _plcClient.ReadX0ToX17Async();
                Array.Copy(x, _currentXStates, Fx3uProtocol.PointCount);
                ApplyXStatesToUi(_currentXStates);
                BroadcastDigitalTwinState();

                bool reached = pickPlus90
                    ? x[Mech03IoMap.X3_RotaryPlus90_b1]
                    : x[Mech03IoMap.X4_RotaryMinus90_b2];
                if (reached)
                {
                    rotReached = true;
                    break;
                }
            }

            AppendLog($"[專測旋轉] 旋轉缸{(rotReached ? $"已到位 ({targetAngleText}，耗時 {rotSw.ElapsedMilliseconds} ms)" : $"逾時未偵測到定位點 ({targetAngleText})")}");
            lblStatusDetail.Text = $"專測完成：X10={riseCount} 次 → {(pickPlus90 ? "開口朝左 (+90°)" : "開口朝右 (-90°)")}，旋轉{(rotReached ? "已到位" : "逾時")}。";

            // 停留 0.8 秒讓現場目視確認吸盤與料件方向，再自動退回推料缸
            await Task.Delay(800);
        }
        catch (Exception ex)
        {
            AppendLog($"[錯誤] 推料開口專測失敗：{ex.Message}");
            lblStatusDetail.Text = $"推料開口專測失敗：{ex.Message}";
        }
        finally
        {
            // 安全復原：關閉推料缸 Y0 OFF 並關閉旋轉缸 Y3/Y4
            try
            {
                if (_plcClient is { IsConnected: true })
                {
                    await _plcClient.ForceYAsync(Mech03IoMap.Y0_PusherExtend_A, false);
                    await _plcClient.ForceYAsync(Mech03IoMap.Y3_RotaryPlus90_B1, false);
                    await _plcClient.ForceYAsync(Mech03IoMap.Y4_RotaryMinus90_B2, false);
                    _currentYStates[Mech03IoMap.Y0_PusherExtend_A] = false;
                    _currentYStates[Mech03IoMap.Y3_RotaryPlus90_B1] = false;
                    _currentYStates[Mech03IoMap.Y4_RotaryMinus90_B2] = false;
                    ApplyYStatesToUi(_currentYStates);
                    BroadcastDigitalTwinState();
                    AppendLog("[專測復原] 已送出 Y0/Y3/Y4 OFF，推料缸退回後端點。");
                }
            }
            catch
            {
                // 忽略斷線時的復原例外
            }

            _isPusherTestRunning = false;
            btnTestPusherDirection.Text = "推料開口專測";
            lblCurrentStateValue.Text = "專測完成（可再次點擊或啟動自動控制）";
            lblCurrentStateValue.ForeColor = Color.FromArgb(21, 128, 61);
            UpdateManualYButtonsEnabled();

            if (wasPolling && chkAutoPoll.Checked && _plcClient is { IsConnected: true })
            {
                pollTimer.Start();
            }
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

    private void NudSimSpeed_ValueChanged(object? sender, EventArgs e)
    {
        if (_plcClient is Fx3uSimulatorClient simClient)
        {
            simClient.SimulationSpeed = (double)nudSimSpeed.Value;
            AppendLog($"[模擬速度] 已調整為 {simClient.SimulationSpeed:0.0}x");
        }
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
            // 步序 2 推料期間略過重複 ReadY，全力高速讀取 X0~X17 以精準捕捉 X10 計數器 k
            bool isFastScanStep02 = _autoControlEnabled
                                 && _mech03Controller.CurrentState == MachineState.Step02_PushAndCountK;

            bool[] xStates = await _plcClient.ReadX0ToX17Async();
            Array.Copy(xStates, _currentXStates, Fx3uProtocol.PointCount);

            if (!isFastScanStep02)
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

                UpdateVisionTabUi();

        if (_visionControlActive)
                {
                    DigitalTwinStateDto.ApplyVisionLampOverride(snapshot.DesiredY, _visionLabel);
                }

                await SyncDesiredYOutputsAsync(snapshot.DesiredY, skipRefreshRead: isFastScanStep02);
                _lastPanelInputs = panelInputs;
                _lastAutoSnapshot = snapshot;
                ApplyAutoSnapshotToUi(snapshot);
                UpdateWorkflowWindow();

                // 步序 2 推料期間自動切到極速 15ms 輪詢間隔，離開步序 2 立即恢復使用者設定間隔
                int targetInterval = snapshot.State == MachineState.Step02_PushAndCountK
                    ? 15
                    : (int)nudPollInterval.Value;
                if (pollTimer.Interval != targetInterval)
                {
                    pollTimer.Interval = targetInterval;
                }
            }
            else if (_visionControlActive)
            {
                bool[] desiredY = (bool[])_currentYStates.Clone();
                DigitalTwinStateDto.ApplyVisionLampOverride(desiredY, _visionLabel);
                await SyncDesiredYOutputsAsync(desiredY, skipRefreshRead: false);
            }

            ApplyYStatesToUi(_currentYStates);
            BroadcastDigitalTwinState();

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
        lblCurrentStateValue.ForeColor = snapshot.State == MachineState.Step22_EmergencyStop
            ? Color.FromArgb(220, 38, 38)
            : snapshot.State is MachineState.Step01_Standby or MachineState.Step25_HomingComplete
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
            true => $"凹槽在右 (k={snapshot.DirectionPulseK}, +90°)",
            false => $"凹槽在左 (k={snapshot.DirectionPulseK}, -90°)",
            null => $"計數器 k={snapshot.DirectionPulseK}"
        };

        if (!string.IsNullOrWhiteSpace(snapshot.DirectionDecisionLog))
        {
            AppendLog(snapshot.DirectionDecisionLog);
        }

        int stepIdx = snapshot.State switch
        {
            MachineState.Step01_Standby => 0,
            MachineState.Step02_PushAndCountK => 1,
            MachineState.Step03_JudgeDirection => 2,
            MachineState.Step04_RotateMinus90 or MachineState.Step04Prime_RotatePlus90 => 3,
            MachineState.Step05_LiftDownToPick or MachineState.Step05_TuningPause => 4,
            MachineState.Step06_VacuumSuction => 5,
            MachineState.Step07_PusherRetract => 6,
            MachineState.Step08_LiftUpWithPart => 7,
            MachineState.Step09_RotateToZero => 8,
            MachineState.Step10_LiftDownToDrop or MachineState.Step10_TuningPause => 9,
            MachineState.Step11_VacuumRelease => 10,
            MachineState.Step12_LiftUpAfterDrop => 11,
            MachineState.Step13_ModeJudgeAndClear => 12,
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

        if (snapshot.CompletedCycles < _lastNotifiedCompletedCycles)
        {
            _lastNotifiedCompletedCycles = snapshot.CompletedCycles;
        }
        else if (snapshot.CompletedCycles > _lastNotifiedCompletedCycles)
        {
            _lastNotifiedCompletedCycles = snapshot.CompletedCycles;
            _ = NotifyLocalLlmsOnDischargeAsync(isManualTest: false);
        }
    }

    private async void BtnAutoLlmTestSend_Click(object? sender, EventArgs e)
    {
        await NotifyLocalLlmsOnDischargeAsync(isManualTest: true);
    }

    private void BtnAutoLlmShowReply_Click(object? sender, EventArgs e)
    {
        string content = _autoLlmReplyHistory.Count == 0
            ? "尚無本地端 LLM 回覆紀錄。"
            : string.Join(Environment.NewLine + new string('─', 48) + Environment.NewLine, _autoLlmReplyHistory);

        using var dlg = new Form
        {
            Text = "本地端模型出料通知回覆紀錄",
            Size = new Size(680, 440),
            StartPosition = FormStartPosition.CenterParent,
            BackColor = Color.White
        };
        var txt = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Microsoft JhengHei UI", 9.5F, FontStyle.Regular),
            Text = content
        };
        dlg.Controls.Add(txt);
        dlg.ShowDialog(this);
    }

    private async Task NotifyLocalLlmsOnDischargeAsync(bool isManualTest)
    {
        bool useOllama = chkAutoLlmOllama.Checked;
        bool useAnythingLlm = chkAutoLlmAnythingLlm.Checked;
        bool useLmStudio = chkAutoLlmLmStudio.Checked;
        bool useGemini = chkAutoLlmGemini.Checked;

        if (!useOllama && !useAnythingLlm && !useLmStudio && !useGemini)
        {
            if (isManualTest)
            {
                lblAutoLlmStatus.Text = "狀態：請先勾選至少一個模型（Ollama / AnythingLLM / LM Studio / Gemini）";
                lblAutoLlmStatus.ForeColor = Color.FromArgb(180, 83, 9);
            }
            return;
        }

        string message = string.IsNullOrWhiteSpace(txtAutoLlmMessage.Text)
            ? "完成一個工件"
            : txtAutoLlmMessage.Text.Trim();

        string triggerLabel = isManualTest ? "手動測試" : $"完成出料（第 {_lastNotifiedCompletedCycles} 件）";
        lblAutoLlmStatus.Text = $"狀態：{triggerLabel}，正在送出至已勾選 LLM…";
        lblAutoLlmStatus.ForeColor = Color.FromArgb(37, 99, 235);
        txtAutoLlmReply.Text = $"等待 LLM 回覆中…（{triggerLabel}）";
        AppendLog($"[本地端 LLM] {triggerLabel} → 送出訊息：「{message}」");

        var tasks = new List<Task<string>>();

        if (useOllama)
        {
            string ollamaUrl = txtOllamaBaseUrl.Text.Trim();
            string ollamaModel = string.IsNullOrWhiteSpace(cboOllamaModel.Text)
                ? OllamaApiDefaults.DefaultModel
                : cboOllamaModel.Text.Trim();
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    _ollamaClient.SetBaseUrl(ollamaUrl);
                    var req = new OllamaChatRequest
                    {
                        Model = ollamaModel,
                        Messages = [new OllamaChatMessage { Role = "user", Content = message }],
                        Stream = false
                    };
                    RestApiResult<OllamaChatResponse> res = await _ollamaClient.ChatAsync(req);
                    return res.IsSuccess
                        ? $"[Ollama / {ollamaModel}] ({res.ElapsedMs} ms)\r\n{res.Data?.Message?.Content ?? string.Empty}"
                        : $"[Ollama / 失敗] {res.ErrorMessage}";
                }
                catch (Exception ex)
                {
                    return $"[Ollama / 例外] {ex.Message}";
                }
            }));
        }

        if (useAnythingLlm)
        {
            string anyUrl = txtAnyLlmBaseUrl.Text.Trim();
            string anyKey = txtAnyLlmApiKey.Text.Trim();
            string anyWs = string.IsNullOrWhiteSpace(cboAnyLlmWorkspace.Text)
                ? AnythingLlmDefaults.DefaultWorkspace
                : cboAnyLlmWorkspace.Text.Trim();
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    _anythingLlmClient.Configure(anyUrl, anyKey);
                    var req = new AnythingLlmChatRequest { Message = message, Mode = "chat" };
                    RestApiResult<AnythingLlmChatResponse> res = await _anythingLlmClient.ChatAsync(anyWs, req);
                    return res.IsSuccess
                        ? $"[AnythingLLM / {anyWs}] ({res.ElapsedMs} ms)\r\n{res.Data?.TextResponse ?? string.Empty}"
                        : $"[AnythingLLM / 失敗] {res.ErrorMessage}";
                }
                catch (Exception ex)
                {
                    return $"[AnythingLLM / 例外] {ex.Message}";
                }
            }));
        }

        if (useLmStudio)
        {
            string lmUrl = txtLmStudioBaseUrl.Text.Trim();
            string lmModel = string.IsNullOrWhiteSpace(cboLmStudioModel.Text)
                ? LmStudioDefaults.DefaultModel
                : cboLmStudioModel.Text.Trim();
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    _lmStudioClient.SetBaseUrl(lmUrl);
                    var req = new LmStudioChatCompletionsRequest
                    {
                        Model = lmModel,
                        Messages = [new LmStudioChatMessage { Role = "user", Content = message }],
                        Temperature = 0.7,
                        Stream = false
                    };
                    RestApiResult<LmStudioChatCompletionsResponse> res = await _lmStudioClient.ChatCompletionsAsync(req);
                    return res.IsSuccess
                        ? $"[LM Studio / {lmModel}] ({res.ElapsedMs} ms)\r\n{res.Data?.ExtractAssistantText() ?? string.Empty}"
                        : $"[LM Studio / 失敗] {res.ErrorMessage}";
                }
                catch (Exception ex)
                {
                    return $"[LM Studio / 例外] {ex.Message}";
                }
            }));
        }

        if (useGemini)
        {
            string geminiUrl = txtGeminiBaseUrl.Text.Trim();
            string geminiKey = txtGeminiApiKey.Text.Trim();
            string geminiModel = string.IsNullOrWhiteSpace(cboGeminiModel.Text)
                ? GeminiDefaults.DefaultModel
                : cboGeminiModel.Text.Trim();
            tasks.Add(Task.Run(async () =>
            {
                try
                {
                    _geminiClient.Configure(geminiUrl, geminiKey);
                    GeminiGenerateRequest req = GeminiDefaults.CreateSampleGenerateRequest(message);
                    RestApiResult<GeminiGenerateResponse> res = await _geminiClient.GenerateContentAsync(geminiModel, req);
                    return res.IsSuccess
                        ? $"[Gemini / {geminiModel}] ({res.ElapsedMs} ms)\r\n{res.Data?.ExtractText() ?? string.Empty}"
                        : $"[Gemini / 失敗] {res.ErrorMessage}";
                }
                catch (Exception ex)
                {
                    return $"[Gemini / 例外] {ex.Message}";
                }
            }));
        }

        string[] results = await Task.WhenAll(tasks);
        string entry = $"[{DateTime.Now:HH:mm:ss}] {triggerLabel}｜訊息：「{message}」\r\n" +
                       string.Join("\r\n\r\n", results);

        _autoLlmReplyHistory.Insert(0, entry);
        if (_autoLlmReplyHistory.Count > 30)
        {
            _autoLlmReplyHistory.RemoveAt(_autoLlmReplyHistory.Count - 1);
        }

        bool anyFailed = results.Any(r => r.Contains("失敗]") || r.Contains("例外]"));
        if (!IsDisposed)
        {
            txtAutoLlmReply.Text = string.Join("\r\n\r\n", results);
            lblAutoLlmStatus.Text = anyFailed
                ? $"狀態：{triggerLabel} 已送出，但部分模型回傳錯誤（點「查看回覆」檢視）"
                : $"狀態：{triggerLabel} 已成功通知 {results.Length} 個模型（點「查看回覆」檢視）";
            lblAutoLlmStatus.ForeColor = anyFailed
                ? Color.FromArgb(220, 38, 38)
                : Color.FromArgb(21, 128, 61);
        }

        foreach (string r in results)
        {
            string firstLine = r.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? r;
            AppendLog($"[本地端 LLM 回覆] {firstLine}");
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
            BroadcastDigitalTwinState();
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

        lampVisionRed.IsOn = states[Mech03IoMap.Y15_RedLamp_RL];
        lampVisionYellow.IsOn = states[Mech03IoMap.Y16_YellowLamp_YL];
        lampVisionGreen.IsOn = states[Mech03IoMap.Y17_GreenLamp_GL];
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
        _geminiClient.Dispose();
        _lmStudioClient.Dispose();
        _anythingLlmClient.Dispose();
        _ollamaClient.Dispose();
        DisconnectPlc();
        StopAndDisposeDigitalTwinServer();
        base.OnFormClosing(e);
    }
}
