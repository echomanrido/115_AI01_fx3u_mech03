using Fx3uMonitor.Automation;

namespace Fx3uMonitor;

/// <summary>
/// 原始碼即時反白追蹤工具（同時支援 C# Mech03Controller.cs 與 JavaScript Web3D/app.js）。
/// </summary>
public static class SourceCodeMapper
{
    public static string? ResolveCSharpControllerPath()
    {
        string baseCopy = Path.Combine(AppContext.BaseDirectory, "SourceCode", "Mech03Controller.cs");
        if (File.Exists(baseCopy))
        {
            return baseCopy;
        }

        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        for (int i = 0; i < 6 && dir is not null; i++)
        {
            string c1 = Path.Combine(dir.FullName, "Automation", "Mech03Controller.cs");
            if (File.Exists(c1)) return c1;

            string c2 = Path.Combine(dir.FullName, "Fx3uMonitor", "Automation", "Mech03Controller.cs");
            if (File.Exists(c2)) return c2;

            dir = dir.Parent;
        }

        return null;
    }

    public static string? ResolveJavaScriptAppPath()
    {
        string baseCopy = Path.Combine(AppContext.BaseDirectory, "Web3D", "app.js");
        if (File.Exists(baseCopy))
        {
            return baseCopy;
        }

        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        for (int i = 0; i < 6 && dir is not null; i++)
        {
            string c1 = Path.Combine(dir.FullName, "Web3D", "app.js");
            if (File.Exists(c1)) return c1;

            string c2 = Path.Combine(dir.FullName, "Fx3uMonitor", "Web3D", "app.js");
            if (File.Exists(c2)) return c2;

            dir = dir.Parent;
        }

        return null;
    }

    /// <summary>
    /// 從實際 C# 原始碼文字動態找出每個 SFC 步序對應的 1-based 行號。
    /// </summary>
    public static Dictionary<string, int> BuildCSharpStepLineMap(string[] lines)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        void MapMarker(string stepCode, string needle)
        {
            int line = FindLine(lines, needle);
            if (line > 0) map[stepCode] = line;
        }

        MapMarker("INIT", "case MachineState.Uninitialized:");
        MapMarker("1", "case MachineState.Step01_Standby:");
        MapMarker("2", "private void HandleStep02(");
        MapMarker("3", "case MachineState.Step03_JudgeDirection:");
        MapMarker("4", "case MachineState.Step04_RotateMinus90:");
        MapMarker("4'", "case MachineState.Step04Prime_RotatePlus90:");
        MapMarker("5", "case MachineState.Step05_LiftDownToPick:");
        MapMarker("5#", "case MachineState.Step05_TuningPause:");
        MapMarker("6", "case MachineState.Step06_VacuumSuction:");
        MapMarker("7", "case MachineState.Step07_PusherRetract:");
        MapMarker("8", "case MachineState.Step08_LiftUpWithPart:");
        MapMarker("9", "case MachineState.Step09_RotateToZero:");
        MapMarker("10", "case MachineState.Step10_LiftDownToDrop:");
        MapMarker("10#", "case MachineState.Step10_TuningPause:");
        MapMarker("11", "case MachineState.Step11_VacuumRelease:");
        MapMarker("12", "case MachineState.Step12_LiftUpAfterDrop:");
        MapMarker("13", "case MachineState.Step13_ModeJudgeAndClear:");
        MapMarker("22", "if (panel.EmsTriggered)");
        MapMarker("23", "case MachineState.Step23_HomingLiftUp:");
        MapMarker("24", "case MachineState.Step24_HomingReleaseAndWaitT1:");
        MapMarker("25", "case MachineState.Step25_HomingComplete:");

        return map;
    }

    /// <summary>
    /// 從實際 JavaScript (app.js) 原始碼文字動態找出每個 SFC 步序對應的 1-based 行號。
    /// 只比對程式碼行首（TrimStart 後），避免誤命中字串表格。
    /// </summary>
    public static Dictionary<string, int> BuildJavaScriptStepLineMap(string[] lines)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        void MapPrefix(string stepCode, params string[] prefixes)
        {
            foreach (string prefix in prefixes)
            {
                int line = FindLineByTrimmedPrefix(lines, prefix);
                if (line > 0)
                {
                    map[stepCode] = line;
                    return;
                }
            }
        }

        MapPrefix("INIT", "this.stepCode = 'INIT';");
        MapPrefix("1", "case '1':", "this.stepCode = '1';");
        MapPrefix("2", "case '2':");
        MapPrefix("3", "case '3':");
        MapPrefix("4", "case '4':");
        MapPrefix("4'", "case \"4'\":");
        MapPrefix("5", "case '5':");
        MapPrefix("5#", "case '5#':", "if (this.stepCode === '5#')");
        MapPrefix("6", "case '6':");
        MapPrefix("7", "case '7':");
        MapPrefix("8", "case '8':");
        MapPrefix("9", "case '9':");
        MapPrefix("10", "case '10':");
        MapPrefix("10#", "case '10#':", "else if (this.stepCode === '10#')");
        MapPrefix("11", "case '11':");
        MapPrefix("12", "case '12':");
        MapPrefix("13", "case '13':");
        MapPrefix("22", "toggleEms()");
        MapPrefix("23", "case '23':");
        MapPrefix("24", "case '24':");
        MapPrefix("25", "case '25':");

        return map;
    }

    private static int FindLineByTrimmedPrefix(string[] lines, string prefix)
    {
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].TrimStart().StartsWith(prefix, StringComparison.Ordinal))
            {
                return i + 1;
            }
        }
        return -1;
    }

    private static int FindLine(string[] lines, string needle)
    {
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Contains(needle, StringComparison.Ordinal))
            {
                return i + 1;
            }
        }
        return -1;
    }
}

/// <summary>
/// 獨立的「原始碼即時反白追蹤視窗」，可切換 C# (Mech03Controller.cs) 與 JavaScript (Web3D/app.js)。
/// 程式執行至哪一步序時，自動捲動並反白對應程式碼行。
/// </summary>
public sealed class SourceCodeTraceForm : Form
{
    private readonly Button _btnLangCs;
    private readonly Button _btnLangJs;
    private readonly Button _btnCopyLine;
    private readonly CheckBox _chkAutoScroll;
    private readonly Label _lblStatus;
    private readonly ListBox _lstCode;

    private readonly string[] _csLines;
    private readonly string[] _jsLines;
    private readonly Dictionary<string, int> _csLineMap;
    private readonly Dictionary<string, int> _jsLineMap;
    private readonly string _csDisplayName;
    private readonly string _jsDisplayName;

    private bool _showingCSharp = true;
    private string _currentStepCode = "INIT";
    private int _highlightedLineIndex = -1; // 0-based

    private readonly Font _codeFont = new("Consolas", 9.8F, FontStyle.Regular);
    private readonly Font _codeBoldFont = new("Consolas", 9.8F, FontStyle.Bold);

    public SourceCodeTraceForm()
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "原始碼即時反白追蹤 — C# (Mech03Controller.cs) / JavaScript (Web3D/app.js)";
        Size = new Size(960, 740);
        MinimumSize = new Size(720, 480);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(15, 23, 42);
        ForeColor = Color.FromArgb(226, 232, 240);
        Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Regular);

        string? csPath = SourceCodeMapper.ResolveCSharpControllerPath();
        _csLines = csPath is not null ? File.ReadAllLines(csPath) : ["// 找不到 Mech03Controller.cs"];
        _csLineMap = SourceCodeMapper.BuildCSharpStepLineMap(_csLines);
        _csDisplayName = csPath is not null ? "Fx3uMonitor/Automation/Mech03Controller.cs" : "Mech03Controller.cs (未找到)";

        string? jsPath = SourceCodeMapper.ResolveJavaScriptAppPath();
        _jsLines = jsPath is not null ? File.ReadAllLines(jsPath) : ["// 找不到 Web3D/app.js"];
        _jsLineMap = SourceCodeMapper.BuildJavaScriptStepLineMap(_jsLines);
        _jsDisplayName = jsPath is not null ? "Fx3uMonitor/Web3D/app.js" : "Web3D/app.js (未找到)";

        // ===== 頂部工具列 =====
        var topBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = 46,
            BackColor = Color.FromArgb(30, 41, 59),
            Padding = new Padding(10, 7, 10, 7)
        };

        _btnLangCs = CreateLangButton("C# · Mech03Controller.cs", active: true);
        _btnLangCs.Location = new Point(10, 7);
        _btnLangCs.Width = 210;
        _btnLangCs.Click += (_, _) => SwitchLanguage(showCSharp: true);

        _btnLangJs = CreateLangButton("JS · Web3D/app.js", active: false);
        _btnLangJs.Location = new Point(228, 7);
        _btnLangJs.Width = 170;
        _btnLangJs.Click += (_, _) => SwitchLanguage(showCSharp: false);

        _chkAutoScroll = new CheckBox
        {
            Text = "自動捲動至執行行",
            AutoSize = true,
            Checked = true,
            ForeColor = Color.FromArgb(226, 232, 240),
            Location = new Point(418, 12)
        };

        _btnCopyLine = new Button
        {
            Text = "複製反白行",
            Dock = DockStyle.Right,
            Width = 104,
            BackColor = Color.FromArgb(51, 65, 85),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand
        };
        _btnCopyLine.FlatAppearance.BorderSize = 0;
        _btnCopyLine.Click += (_, _) =>
        {
            if (_lstCode is not null && _highlightedLineIndex >= 0 && _highlightedLineIndex < _lstCode.Items.Count)
            {
                Clipboard.SetText($"L{_highlightedLineIndex + 1}: {_lstCode.Items[_highlightedLineIndex]}");
            }
        };

        topBar.Controls.AddRange([_btnLangCs, _btnLangJs, _chkAutoScroll, _btnCopyLine]);

        // ===== 狀態列 =====
        _lblStatus = new Label
        {
            Dock = DockStyle.Top,
            Height = 30,
            BackColor = Color.FromArgb(15, 23, 42),
            ForeColor = Color.FromArgb(147, 197, 253),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 12, 0),
            Font = new Font("Consolas", 9F, FontStyle.Bold),
            Text = "等待執行步序更新..."
        };

        // ===== 程式碼顯示清單 (OwnerDraw 雙緩衝反白) =====
        _lstCode = new ListBox
        {
            Dock = DockStyle.Fill,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 20,
            BorderStyle = BorderStyle.None,
            BackColor = Color.FromArgb(15, 23, 42),
            ForeColor = Color.FromArgb(226, 232, 240),
            Font = _codeFont,
            HorizontalScrollbar = true,
            IntegralHeight = false
        };
        _lstCode.DrawItem += LstCode_DrawItem;

        Controls.Add(_lstCode);
        Controls.Add(_lblStatus);
        Controls.Add(topBar);

        LoadActiveLines();
    }

    private static Button CreateLangButton(string text, bool active)
    {
        var btn = new Button
        {
            Text = text,
            Height = 32,
            BackColor = active ? Color.FromArgb(37, 99, 235) : Color.FromArgb(51, 65, 85),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Microsoft JhengHei UI", 9F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        btn.FlatAppearance.BorderSize = 0;
        return btn;
    }

    private void SwitchLanguage(bool showCSharp)
    {
        if (_showingCSharp == showCSharp) return;
        _showingCSharp = showCSharp;
        _btnLangCs.BackColor = showCSharp ? Color.FromArgb(37, 99, 235) : Color.FromArgb(51, 65, 85);
        _btnLangJs.BackColor = !showCSharp ? Color.FromArgb(217, 119, 6) : Color.FromArgb(51, 65, 85);
        LoadActiveLines();
        ApplyHighlight(_currentStepCode, statusMessage: null);
    }

    private void LoadActiveLines()
    {
        _lstCode.BeginUpdate();
        _lstCode.Items.Clear();
        string[] lines = _showingCSharp ? _csLines : _jsLines;
        foreach (string line in lines)
        {
            _lstCode.Items.Add(line);
        }
        _lstCode.EndUpdate();
    }

    /// <summary>
    /// 更新並反白目前執行步序對應的原始碼行。
    /// </summary>
    public void UpdateStep(string sfcStepCode, string? statusMessage = null)
    {
        if (IsDisposed) return;

        if (InvokeRequired)
        {
            BeginInvoke(() => UpdateStep(sfcStepCode, statusMessage));
            return;
        }

        _currentStepCode = string.IsNullOrWhiteSpace(sfcStepCode) ? "INIT" : sfcStepCode;
        ApplyHighlight(_currentStepCode, statusMessage);
    }

    private void ApplyHighlight(string stepCode, string? statusMessage)
    {
        var map = _showingCSharp ? _csLineMap : _jsLineMap;
        string displayName = _showingCSharp ? _csDisplayName : _jsDisplayName;

        int prev = _highlightedLineIndex;
        if (map.TryGetValue(stepCode, out int lineNumber1Based))
        {
            _highlightedLineIndex = Math.Clamp(lineNumber1Based - 1, 0, Math.Max(0, _lstCode.Items.Count - 1));
            _lblStatus.Text = $"▶ {displayName}  |  步序：{stepCode}  |  行號：L{lineNumber1Based}" +
                              (string.IsNullOrWhiteSpace(statusMessage) ? "" : $"  —  {statusMessage}");

            if (_chkAutoScroll.Checked && _lstCode.Items.Count > 0)
            {
                int visibleLines = Math.Max(1, _lstCode.ClientSize.Height / _lstCode.ItemHeight);
                _lstCode.TopIndex = Math.Clamp(_highlightedLineIndex - visibleLines / 3, 0, _lstCode.Items.Count - 1);
            }
        }
        else
        {
            _highlightedLineIndex = -1;
            _lblStatus.Text = $"{displayName}  |  步序：{stepCode}（目前無對應反白行）";
        }

        if (prev != _highlightedLineIndex)
        {
            _lstCode.Invalidate();
        }
    }

    private void LstCode_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _lstCode.Items.Count) return;

        Graphics g = e.Graphics;
        bool isActive = e.Index == _highlightedLineIndex;

        Color bgColor = isActive
            ? (_showingCSharp ? Color.FromArgb(30, 64, 175) : Color.FromArgb(146, 64, 14))
            : (e.Index % 2 == 0 ? Color.FromArgb(15, 23, 42) : Color.FromArgb(18, 28, 48));

        Color gutterBg = isActive
            ? (_showingCSharp ? Color.FromArgb(29, 78, 216) : Color.FromArgb(217, 119, 6))
            : Color.FromArgb(22, 32, 51);

        using (var bgBrush = new SolidBrush(bgColor))
        {
            g.FillRectangle(bgBrush, e.Bounds);
        }

        // 左側行號欄
        var gutterRect = new Rectangle(e.Bounds.X, e.Bounds.Y, 62, e.Bounds.Height);
        using (var gutterBrush = new SolidBrush(gutterBg))
        {
            g.FillRectangle(gutterBrush, gutterRect);
        }

        string gutterText = isActive ? $"▶{e.Index + 1,4}" : $"{e.Index + 1,5}";
        TextRenderer.DrawText(
            g,
            gutterText,
            isActive ? _codeBoldFont : _codeFont,
            gutterRect,
            isActive ? Color.White : Color.FromArgb(100, 116, 139),
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

        // 右側程式碼內容
        string rawLine = _lstCode.Items[e.Index]?.ToString() ?? string.Empty;
        string trimmed = rawLine.TrimStart();

        Color textColor = Color.FromArgb(226, 232, 240);
        if (isActive)
        {
            textColor = Color.FromArgb(254, 249, 195);
        }
        else if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("/*", StringComparison.Ordinal) || trimmed.StartsWith("*", StringComparison.Ordinal))
        {
            textColor = Color.FromArgb(100, 180, 120);
        }
        else if (trimmed.StartsWith("case ", StringComparison.Ordinal) || trimmed.StartsWith("private ", StringComparison.Ordinal) || trimmed.StartsWith("public ", StringComparison.Ordinal))
        {
            textColor = Color.FromArgb(147, 197, 253);
        }

        var codeRect = new Rectangle(gutterRect.Right + 10, e.Bounds.Y, Math.Max(10, e.Bounds.Width - gutterRect.Width - 10), e.Bounds.Height);
        TextRenderer.DrawText(
            g,
            rawLine,
            isActive ? _codeBoldFont : _codeFont,
            codeRect,
            textColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _codeFont.Dispose();
            _codeBoldFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
