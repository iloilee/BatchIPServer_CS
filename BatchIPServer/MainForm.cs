using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BatchIPServer
{
    public partial class MainForm : Form
    {
        private static readonly string[] PrefixCycle =
            { "z", "x", "c", "v", "a", "b", "d", "e", "f", "g", "h", "k", "m", "n", "p", "s", "t" };

        private readonly NetworkService _net = new NetworkService();
        private readonly string _appDir;
        private readonly string _configPath;
        private readonly string _backupDir;
        private readonly List<AdapterItem> _adapters = new List<AdapterItem>();
        private AppConfig _savedCfg;
        private bool _suppressEvents;
        private bool _isBusy;
        private bool _isCriticalBusy;
        private float _dpiScale = 1.0f;

        // Colors
        private readonly Color _clrBgMain = Color.FromArgb(243, 246, 250);
        private readonly Color _clrCardBg = Color.White;
        private readonly Color _clrBorder = Color.FromArgb(212, 220, 230);
        private readonly Color _clrPrimary = Color.FromArgb(0, 103, 192);
        private readonly Color _clrPrimaryHover = Color.FromArgb(0, 90, 170);
        private readonly Color _clrHeaderBg = Color.FromArgb(234, 240, 248);
        private readonly Color _clrTextMuted = Color.FromArgb(95, 106, 120);
        private readonly Color _clrBtnBg = Color.FromArgb(248, 250, 252);
        private readonly Color _clrBtnHover = Color.FromArgb(232, 240, 252);

        // Controls
        private GroupBox _gbIp, _gbNet, _gbOpt;
        private TextBox _txtSubnetBase, _txtNamePrefix, _txtGw1, _txtGw2, _txtDns1, _txtDns2, _txtLog, _txtOnboardPrefix;
        private ComboBox _cmbSubnetMask, _cmbGwMode, _cmbOnboardCard;
        private NumericUpDown _numStartOctet, _numOnboardOctet;
        private RadioButton _rbAsc, _rbDesc;
        private CheckBox _chkRename, _chkSetDns, _chkClearOld, _chkDisableNetbios, _chkDisableFileShare, _chkDisableQoS, _chkDisableIPv6, _chkDisablePowerSave, _chkEnableIcmpFirewall, _chkShowVirtual, _chkOnboardRoot;
        private ContextMenuStrip _ctxGrid;
        private Button _btnNextPrefix, _btnResetDns, _btnTestPing, _btnCheckIp, _btnRollback, _btnRefresh, _btnApply;
        private Button _btnRoot200, _btnRoot250, _btnRoot254, _btnToggleDescCol;
        private bool _isDescCollapsed;
        private Panel _pnlTop, _pnlOnboard, _pnlStatus;
        private FlowLayoutPanel _flwToolbarBtns;
        private Label _lblSummary, _lblOnboardAlert, _lblStatus;
        private ProgressBar _prgStatus;
        private ToolTip _toolTip;
        private SplitContainer _splitMain;
        private DataGridView _dgv;

        private sealed class AdapterChoiceItem
        {
            public int InterfaceIndex { get; set; }
            public string Display { get; set; } = "";
            public override string ToString() => Display;
        }

        public MainForm()
        {
            InitializeComponent();
            using (var g = this.CreateGraphics())
            {
                _dpiScale = Math.Max(1.0f, g.DpiX / 96.0f);
            }

            var workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
            int targetW = Math.Min(D(1480), (int)(workArea.Width * 0.94));
            int targetH = Math.Min(D(860), (int)(workArea.Height * 0.92));
            this.MinimumSize = new Size(Math.Min(D(1020), workArea.Width - 20), Math.Min(D(620), workArea.Height - 20));
            this.Size = new Size(targetW, targetH);
            CenterOnScreen(workArea);

            string exeDir = Path.GetDirectoryName(Application.ExecutablePath);
            _appDir = string.IsNullOrEmpty(exeDir) ? AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\') : exeDir;
            try
            {
                string testBackup = Path.Combine(_appDir, "BatchIP_Backups");
                if (!Directory.Exists(testBackup)) Directory.CreateDirectory(testBackup);
                string probe = Path.Combine(testBackup, ".write_test");
                File.WriteAllText(probe, "1");
                File.Delete(probe);
                _backupDir = testBackup;
            }
            catch
            {
                _appDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BatchIPServer");
                _backupDir = Path.Combine(_appDir, "BatchIP_Backups");
                if (!Directory.Exists(_backupDir)) Directory.CreateDirectory(_backupDir);
            }
            _configPath = Path.Combine(_appDir, "BatchIP_Config.json");

            try { this.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            _savedCfg = _net.LoadConfig(_configPath);
            BuildUi();
            WireEvents();
        }

        private int D(int px) => (int)Math.Round(px * _dpiScale);

        private void BuildUi()
        {
            this.Font = new Font("Segoe UI", 9F);
            this.BackColor = _clrBgMain;
            var regularFont = new Font("Segoe UI", 9F, FontStyle.Regular);
            _toolTip = new ToolTip(this.components);

            // --- Top 3-Column Container (Auto-scaling height for DPI) ---
            _pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = D(306),
                Padding = new Padding(D(10), D(8), D(10), D(4))
            };

            var tlpTop = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1
            };
            tlpTop.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32F));
            tlpTop.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32F));
            tlpTop.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36F));
            tlpTop.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            _pnlTop.Controls.Add(tlpTop);

            // =========================================================================
            // Card 1: Dải IP & Sinh số thứ tự (Dùng TableLayoutPanel để không bao giờ đè chữ)
            // =========================================================================
            _gbIp = CreateCard("1. Dải IP && Sinh số thứ tự");
            tlpTop.Controls.Add(_gbIp, 0, 0);

            var tlpIp = MakeCardGrid(7);
            tlpIp.ColumnCount = 2;
            tlpIp.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tlpIp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int r = 0; r < 6; r++) tlpIp.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tlpIp.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            _gbIp.Controls.Add(tlpIp);

            // Row 0: Preset nhanh
            tlpIp.Controls.Add(MakeCellLabel("Preset nhanh:", regularFont), 0, 0);
            var pnlSubBtns = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 2, 0, 4), Height = D(30) };
            pnlSubBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48F));
            pnlSubBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52F));
            var btnSub1 = MakeGridButton("192.168.1.", regularFont);
            var btnSub254 = MakeGridButton("192.168.254.", regularFont);
            btnSub1.Margin = new Padding(0, 0, D(4), 0);
            btnSub254.Margin = new Padding(D(2), 0, 0, 0);
            pnlSubBtns.Controls.Add(btnSub1, 0, 0);
            pnlSubBtns.Controls.Add(btnSub254, 1, 0);
            tlpIp.Controls.Add(pnlSubBtns, 1, 0);

            // Row 1: 3 octet đầu + Subnet Mask
            tlpIp.Controls.Add(MakeCellLabel("3 octet đầu:", regularFont), 0, 1);
            var pnlSubInputs = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 2, 0, 4), Height = D(28) };
            pnlSubInputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
            pnlSubInputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));
            _txtSubnetBase = new TextBox { Text = _savedCfg.SubnetBase, Font = regularFont, Dock = DockStyle.Fill, Margin = new Padding(0, 1, D(4), 0) };
            _cmbSubnetMask = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = regularFont, Dock = DockStyle.Fill, Margin = new Padding(D(2), 1, 0, 0) };
            _cmbSubnetMask.Items.AddRange(new object[] { "255.255.255.0 (/24)", "255.255.0.0 (/16)", "255.255.255.128 (/25)", "255.255.255.192 (/26)" });
            _cmbSubnetMask.SelectedItem = _savedCfg.SubnetMask;
            if (_cmbSubnetMask.SelectedIndex < 0) _cmbSubnetMask.SelectedIndex = 0;
            pnlSubInputs.Controls.Add(_txtSubnetBase, 0, 0);
            pnlSubInputs.Controls.Add(_cmbSubnetMask, 1, 0);
            tlpIp.Controls.Add(pnlSubInputs, 1, 1);

            // Row 2: IP bắt đầu (.x) + Tăng/Giảm
            tlpIp.Controls.Add(MakeCellLabel("IP bắt đầu (.x):", regularFont), 0, 2);
            var flwStart = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 4) };
            _numStartOctet = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 254,
                Value = Math.Max(1, Math.Min(254, _savedCfg.StartOctet)),
                Font = regularFont,
                Width = D(62),
                Margin = new Padding(0, 1, D(8), 0)
            };
            _rbAsc = new RadioButton { Text = "Tăng (+1)", Font = regularFont, ForeColor = Color.Black, AutoSize = true, Margin = new Padding(0, 3, D(8), 0) };
            _rbDesc = new RadioButton { Text = "Giảm (-1)", Font = regularFont, ForeColor = Color.Black, AutoSize = true, Margin = new Padding(0, 3, 0, 0) };
            if (_savedCfg.Direction == "Down") _rbDesc.Checked = true; else _rbAsc.Checked = true;
            flwStart.Controls.AddRange(new Control[] { _numStartOctet, _rbAsc, _rbDesc });
            tlpIp.Controls.Add(flwStart, 1, 2);

            // Row 3: Preset .200 / .253 (chiếm 2 cột)
            var pnlSeqBtns = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 4, 0, 6), Height = D(30) };
            pnlSeqBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            pnlSeqBtns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            var btnSeq200 = MakeGridButton("Preset: .200, .201, .202...", regularFont);
            var btnSeq253 = MakeGridButton("Preset: .253, .252, .251...", regularFont);
            btnSeq200.Margin = new Padding(0, 0, D(4), 0);
            btnSeq253.Margin = new Padding(D(2), 0, 0, 0);
            pnlSeqBtns.Controls.Add(btnSeq200, 0, 0);
            pnlSeqBtns.Controls.Add(btnSeq253, 1, 0);
            tlpIp.Controls.Add(pnlSeqBtns, 0, 3);
            tlpIp.SetColumnSpan(pnlSeqBtns, 2);

            // Row 4: Đổi tên card theo IP
            _chkRename = new CheckBox
            {
                Text = "Đổi tên card theo IP (VD: z200, z201, z202...)",
                Font = regularFont,
                ForeColor = Color.Black,
                Checked = true,
                AutoSize = true,
                Margin = new Padding(0, D(6), 0, D(4))
            };
            tlpIp.Controls.Add(_chkRename, 0, 4);
            tlpIp.SetColumnSpan(_chkRename, 2);

            // Row 5: Ký tự tiền tố + Xoay ký tự
            tlpIp.Controls.Add(MakeCellLabel("Ký tự tiền tố:", regularFont), 0, 5);
            var flwPrefix = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 0) };
            _txtNamePrefix = new TextBox { Font = regularFont, Width = D(58), Margin = new Padding(0, 2, D(6), 0) };
            _btnNextPrefix = MakeFlatButton("Xoay ký tự", 0, 0, D(98), D(27), regularFont);
            _btnNextPrefix.Margin = new Padding(0);
            flwPrefix.Controls.AddRange(new Control[] { _txtNamePrefix, _btnNextPrefix });
            tlpIp.Controls.Add(flwPrefix, 1, 5);

            // =========================================================================
            // Card 2: Gateway & DNS
            // =========================================================================
            _gbNet = CreateCard("2. Gateway (1 hoặc 2 Gateway) && DNS");
            tlpTop.Controls.Add(_gbNet, 1, 0);

            var tlpNet = MakeCardGrid(7);
            tlpNet.ColumnCount = 2;
            tlpNet.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tlpNet.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int r = 0; r < 6; r++) tlpNet.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tlpNet.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            _gbNet.Controls.Add(tlpNet);

            // Row 0: Chế độ Gateway
            tlpNet.Controls.Add(MakeCellLabel("Chế độ:", regularFont), 0, 0);
            _cmbGwMode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = regularFont, Dock = DockStyle.Fill, Margin = new Padding(0, 2, 0, 4) };
            _cmbGwMode.Items.AddRange(new object[]
            {
                "Chung 1 Gateway (Tất cả dùng Gateway 1)",
                "Chỉ card đầu dùng Gateway 1 (Còn lại trống)",
                "2 Gateway - Chia nửa (Đầu Gateway 1 / Sau Gateway 2)",
                "2 Gateway - Xen kẽ (Lẻ Gateway 1 / Chẵn Gateway 2)",
                "Tùy chỉnh từng card trên bảng"
            });
            _cmbGwMode.SelectedIndex = 0;
            tlpNet.Controls.Add(_cmbGwMode, 1, 0);

            // Row 1: Gateway 1
            tlpNet.Controls.Add(MakeCellLabel("Gateway 1:", regularFont), 0, 1);
            var pnlGw1 = MakeTwoColRow(52F, 48F, D(28));
            _txtGw1 = new TextBox { Text = _savedCfg.Gateway1, Font = regularFont, Dock = DockStyle.Fill, Margin = new Padding(0, 2, D(6), 0) };
            pnlGw1.Controls.Add(_txtGw1, 0, 0);
            pnlGw1.Controls.Add(MakeInlineMuted("(Gateway chính)", regularFont), 1, 0);
            tlpNet.Controls.Add(pnlGw1, 1, 1);

            // Row 2: Gateway 2
            tlpNet.Controls.Add(MakeCellLabel("Gateway 2:", regularFont), 0, 2);
            var pnlGw2 = MakeTwoColRow(52F, 48F, D(28));
            _txtGw2 = new TextBox { Text = _savedCfg.Gateway2, Font = regularFont, Dock = DockStyle.Fill, Margin = new Padding(0, 2, D(6), 0) };
            pnlGw2.Controls.Add(_txtGw2, 0, 0);
            pnlGw2.Controls.Add(MakeInlineMuted("(Trống nếu chỉ 1 GW)", regularFont), 1, 0);
            tlpNet.Controls.Add(pnlGw2, 1, 2);

            // Row 3: Checkbox DNS
            _chkSetDns = new CheckBox
            {
                Text = "Cấu hình DNS cho các card được chọn",
                Font = regularFont,
                ForeColor = Color.Black,
                Checked = true,
                AutoSize = true,
                Margin = new Padding(0, D(8), 0, D(4))
            };
            tlpNet.Controls.Add(_chkSetDns, 0, 3);
            tlpNet.SetColumnSpan(_chkSetDns, 2);

            // Row 4: DNS Chính + Google DNS
            tlpNet.Controls.Add(MakeCellLabel("DNS Chính:", regularFont), 0, 4);
            var pnlDns1 = MakeTwoColRow(48F, 52F, D(29));
            _txtDns1 = new TextBox { Text = _savedCfg.Dns1, Font = regularFont, Dock = DockStyle.Fill, Margin = new Padding(0, 2, D(6), 0) };
            _btnResetDns = MakeGridButton("Google DNS", regularFont);
            _btnResetDns.Margin = new Padding(0, 0, 0, D(2));
            pnlDns1.Controls.Add(_txtDns1, 0, 0);
            pnlDns1.Controls.Add(_btnResetDns, 1, 0);
            tlpNet.Controls.Add(pnlDns1, 1, 4);

            // Row 5: DNS Phụ + Test Ping mạng
            tlpNet.Controls.Add(MakeCellLabel("DNS Phụ:", regularFont), 0, 5);
            var pnlDns2 = MakeTwoColRow(48F, 52F, D(29));
            _txtDns2 = new TextBox { Text = _savedCfg.Dns2, Font = regularFont, Dock = DockStyle.Fill, Margin = new Padding(0, 2, D(6), 0) };
            _btnTestPing = MakeGridButton("Test Ping mạng", regularFont);
            _btnTestPing.Margin = new Padding(0, 0, 0, D(2));
            _toolTip.SetToolTip(_btnTestPing, "Kiểm tra Ping tới Gateway và 8.8.8.8");
            pnlDns2.Controls.Add(_txtDns2, 0, 0);
            pnlDns2.Controls.Add(_btnTestPing, 1, 0);
            tlpNet.Controls.Add(pnlDns2, 1, 5);

            // =========================================================================
            // Card 3: Tối ưu Server & Thao tác
            // =========================================================================
            _gbOpt = CreateCard("3. Tối ưu Server && Thao tác");
            tlpTop.Controls.Add(_gbOpt, 2, 0);

            var tlpOpt = MakeCardGrid(10);
            tlpOpt.ColumnCount = 1;
            tlpOpt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            for (int r = 0; r < 8; r++) tlpOpt.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tlpOpt.RowStyles.Add(new RowStyle(SizeType.Absolute, D(34)));
            tlpOpt.RowStyles.Add(new RowStyle(SizeType.Absolute, D(38)));
            _gbOpt.Controls.Add(tlpOpt);

            _chkClearOld = MakeFlowOptionCheck("Xóa sạch IP && Gateway cũ trước khi gán", true, regularFont);
            _chkDisableNetbios = MakeFlowOptionCheck("Tắt NetBIOS over TCP/IP", true, regularFont);
            _chkDisableFileShare = MakeFlowOptionCheck("Tắt File and Printer Sharing for Microsoft Networks", true, regularFont);
            _chkDisableQoS = MakeFlowOptionCheck("Tắt QoS Packet Scheduler", true, regularFont);
            _chkDisableIPv6 = MakeFlowOptionCheck("Tắt IPv6 (Internet Protocol Version 6)", true, regularFont);
            _chkDisablePowerSave = MakeFlowOptionCheck("Tắt tiết kiệm điện NIC (Power Saving / EEE)", false, regularFont);
            _chkEnableIcmpFirewall = MakeFlowOptionCheck("Mở Ping (ICMPv4) trên Windows Firewall", false, regularFont);
            _chkShowVirtual = MakeFlowOptionCheck("Hiện cả card ảo (VMware, Hyper-V, VPN...)", false, regularFont);

            tlpOpt.Controls.Add(_chkClearOld, 0, 0);
            tlpOpt.Controls.Add(_chkDisableNetbios, 0, 1);
            tlpOpt.Controls.Add(_chkDisableFileShare, 0, 2);
            tlpOpt.Controls.Add(_chkDisableQoS, 0, 3);
            tlpOpt.Controls.Add(_chkDisableIPv6, 0, 4);
            tlpOpt.Controls.Add(_chkDisablePowerSave, 0, 5);
            tlpOpt.Controls.Add(_chkEnableIcmpFirewall, 0, 6);
            tlpOpt.Controls.Add(_chkShowVirtual, 0, 7);

            var pnlActionRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = new Padding(0, D(4), 0, D(4)) };
            pnlActionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32F));
            pnlActionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
            pnlActionRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30F));

            _btnCheckIp = MakeGridButton("Check trùng IP", regularFont);
            _btnRollback = MakeGridButton("Khôi phục (Rollback)", regularFont);
            _btnRefresh = MakeGridButton("Tải lại NIC", regularFont);
            _btnCheckIp.Margin = new Padding(0, 0, D(4), 0);
            _btnRollback.Margin = new Padding(D(2), 0, D(2), 0);
            _btnRefresh.Margin = new Padding(D(4), 0, 0, 0);

            pnlActionRow.Controls.Add(_btnCheckIp, 0, 0);
            pnlActionRow.Controls.Add(_btnRollback, 1, 0);
            pnlActionRow.Controls.Add(_btnRefresh, 2, 0);
            tlpOpt.Controls.Add(pnlActionRow, 0, 8);

            _btnApply = MakeGridButton("ÁP DỤNG", new Font("Segoe UI", 10F, FontStyle.Bold), true);
            _btnApply.Margin = new Padding(0, D(2), 0, 0);
            tlpOpt.Controls.Add(_btnApply, 0, 9);

            // =========================================================================
            // Middle Toolbar (FlowLayout + Right Summary Label)
            // =========================================================================
            var pnlToolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = D(40),
                Padding = new Padding(D(12), D(4), D(14), D(4))
            };

            var tlpToolbar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            tlpToolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tlpToolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            pnlToolbar.Controls.Add(tlpToolbar);

            _flwToolbarBtns = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            var btnSelectAll = MakeAutoToolbarButton("Chọn tất cả", regularFont);
            var btnSelectUp = MakeAutoToolbarButton("Chỉ chọn card Up", regularFont);
            var btnUnselectAll = MakeAutoToolbarButton("Bỏ chọn hết", regularFont);
            var btnMoveUp = MakeAutoToolbarButton("Lên thứ tự", regularFont);
            var btnMoveDown = MakeAutoToolbarButton("Xuống thứ tự", regularFont);
            var btnBlink = MakeAutoToolbarButton("Nháy cổng NIC", regularFont);
            var btnOpenNcpa = MakeAutoToolbarButton("Mở Network Connections", regularFont);
            _btnToggleDescCol = MakeAutoToolbarButton("Thu gọn NIC", regularFont);
            _toolTip.SetToolTip(_btnToggleDescCol, "Thu gọn hoặc mở rộng cột Phần cứng NIC (hoặc kéo trực tiếp viền tiêu đề cột)");
            _flwToolbarBtns.Controls.AddRange(new Control[]
            {
                btnSelectAll, btnSelectUp, btnUnselectAll, btnMoveUp, btnMoveDown, btnBlink, btnOpenNcpa, _btnToggleDescCol
            });
            tlpToolbar.Controls.Add(_flwToolbarBtns, 0, 0);

            _lblSummary = new Label
            {
                Text = "Đã chọn: 0 / 0 card",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = _clrPrimary,
                TextAlign = ContentAlignment.MiddleRight,
                AutoEllipsis = true,
                Dock = DockStyle.Fill,
                Margin = new Padding(D(8), 0, 0, 0)
            };
            tlpToolbar.Controls.Add(_lblSummary, 1, 0);

            // --- Onboard Notification Banner & Server Root IP Selector ---
            _pnlOnboard = new Panel
            {
                Dock = DockStyle.Top,
                Height = D(66),
                Padding = new Padding(D(16), D(4), D(16), D(4)),
                BackColor = Color.FromArgb(255, 244, 206)
            };
            var tlpOnboard = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = new Padding(0)
            };
            tlpOnboard.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpOnboard.RowStyles.Add(new RowStyle(SizeType.Absolute, D(22)));
            tlpOnboard.RowStyles.Add(new RowStyle(SizeType.Absolute, D(32)));

            _lblOnboardAlert = new Label
            {
                Dock = DockStyle.Fill,
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(133, 77, 14),
                Text = "Đang quét card Onboard..."
            };
            tlpOnboard.Controls.Add(_lblOnboardAlert, 0, 0);

            var flwOnboardRoot = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                WrapContents = false,
                Margin = new Padding(0),
                Padding = new Padding(0, D(2), 0, 0)
            };
            _chkOnboardRoot = new CheckBox
            {
                Text = "Đặt IP gốc Server (CCU):",
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(20, 45, 85),
                Checked = _savedCfg.OnboardRootEnabled,
                AutoSize = true,
                Margin = new Padding(0, D(4), D(6), 0)
            };
            _cmbOnboardCard = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = regularFont,
                Width = D(220),
                Margin = new Padding(0, D(1), D(10), 0)
            };
            var lblRootOctet = new Label
            {
                Text = "IP gốc (.x):",
                Font = regularFont,
                ForeColor = Color.Black,
                AutoSize = true,
                Margin = new Padding(0, D(5), D(4), 0)
            };
            _numOnboardOctet = new NumericUpDown
            {
                Minimum = 1,
                Maximum = 254,
                Value = Math.Max(1, Math.Min(254, _savedCfg.OnboardRootOctet)),
                Font = regularFont,
                Width = D(54),
                Margin = new Padding(0, D(2), D(6), 0)
            };
            _btnRoot200 = MakeFlatButton(".200", 0, 0, D(44), D(24), regularFont);
            _btnRoot200.Margin = new Padding(0, D(1), D(4), 0);
            _btnRoot250 = MakeFlatButton(".250", 0, 0, D(44), D(24), regularFont);
            _btnRoot250.Margin = new Padding(0, D(1), D(4), 0);
            _btnRoot254 = MakeFlatButton(".254", 0, 0, D(44), D(24), regularFont);
            _btnRoot254.Margin = new Padding(0, D(1), D(10), 0);

            var lblRootPrefix = new Label
            {
                Text = "Tên:",
                Font = regularFont,
                ForeColor = Color.Black,
                AutoSize = true,
                Margin = new Padding(0, D(5), D(4), 0)
            };
            _txtOnboardPrefix = new TextBox
            {
                Text = _savedCfg.OnboardRootPrefix,
                Font = regularFont,
                Width = D(52),
                Margin = new Padding(0, D(2), 0, 0)
            };
            _toolTip.SetToolTip(_txtOnboardPrefix, "Tiền tố riêng cho card gốc (VD: on -> on200, ccu -> ccu200). Để trống để giữ tên gốc.");

            flwOnboardRoot.Controls.AddRange(new Control[]
            {
                _chkOnboardRoot, _cmbOnboardCard, lblRootOctet, _numOnboardOctet,
                _btnRoot200, _btnRoot250, _btnRoot254, lblRootPrefix, _txtOnboardPrefix
            });
            tlpOnboard.Controls.Add(flwOnboardRoot, 0, 1);
            _pnlOnboard.Controls.Add(tlpOnboard);

            // --- Workspace SplitContainer ---
            var pnlWorkspace = new Panel { Dock = DockStyle.Fill, Padding = new Padding(D(14), D(6), D(14), D(10)) };
            _splitMain = new SplitContainer
            {
                Size = new Size(D(1260), D(420)),
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterWidth = D(6),
                Panel1MinSize = D(110),
                Panel2MinSize = D(85),
                SplitterDistance = D(250)
            };
            pnlWorkspace.Controls.Add(_splitMain);

            // DataGridView
            _dgv = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeColumns = true,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = Color.FromArgb(230, 235, 242),
                EnableHeadersVisualStyles = false,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
                ColumnHeadersHeight = D(34),
                ShowCellToolTips = true
            };
            _dgv.RowTemplate.Height = D(28);
            _dgv.DefaultCellStyle.SelectionBackColor = Color.FromArgb(214, 232, 252);
            _dgv.DefaultCellStyle.SelectionForeColor = Color.FromArgb(18, 28, 42);
            _dgv.ColumnHeadersDefaultCellStyle.BackColor = _clrHeaderBg;
            _dgv.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(25, 38, 56);
            _dgv.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);

            _dgv.Columns.Add(new DataGridViewCheckBoxColumn { Name = "colSelect", HeaderText = "Chọn", Width = D(50) });
            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colCurrName", HeaderText = "Tên hiện tại", Width = D(95), ReadOnly = true });
            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colType", HeaderText = "Loại card", Width = D(104), ReadOnly = true });
            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colInfo", HeaderText = "Trạng thái · Tốc độ", Width = D(135), ReadOnly = true });
            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colDesc", HeaderText = "Phần cứng NIC", Width = D(220), MinimumWidth = D(60), ReadOnly = true, AutoSizeMode = DataGridViewAutoSizeColumnMode.None, Resizable = DataGridViewTriState.True });
            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colCurrIp", HeaderText = "IP hiện tại", Width = D(138), ReadOnly = true });
            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colNewName", HeaderText = "Tên mới", Width = D(82) });
            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colNewIP", HeaderText = "IP mới", Width = D(118) });
            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colPrefix", HeaderText = "Prefix", Width = D(56) });

            var colGwRole = new DataGridViewComboBoxColumn { Name = "colGwRole", HeaderText = "Chọn Gateway", Width = D(108) };
            colGwRole.Items.AddRange("Gateway 1", "Gateway 2", "Không");
            _dgv.Columns.Add(colGwRole);

            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colNewGW", HeaderText = "Gateway mới", Width = D(114), ReadOnly = true });
            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colMetric", HeaderText = "Metric", Width = D(72) });
            _dgv.Columns.Add(new DataGridViewTextBoxColumn { Name = "colNewDNS", HeaderText = "DNS mới", Width = D(116), ReadOnly = true });

            BuildGridContextMenu();
            _splitMain.Panel1.Controls.Add(_dgv);

            // Log Header + Box
            var pnlLogBar = new Panel { Dock = DockStyle.Top, Height = D(30), BackColor = Color.FromArgb(34, 38, 46), Padding = new Padding(D(8), D(3), D(6), D(3)) };
            var tlpLogBar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
            tlpLogBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tlpLogBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            tlpLogBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            pnlLogBar.Controls.Add(tlpLogBar);

            tlpLogBar.Controls.Add(new Label
            {
                Text = "Nhật ký thao tác (Log)  —  Mẹo: Sửa trực tiếp [Tên mới], [IP mới], [Chọn Gateway], [Metric] trên bảng phía trên",
                ForeColor = Color.FromArgb(200, 210, 224),
                Font = new Font("Segoe UI", 8.5F),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Dock = DockStyle.Fill
            }, 0, 0);

            var btnOpenBackup = MakeAutoToolbarButton("Mở thư mục Backup", new Font("Segoe UI", 8F));
            var btnClearLog = MakeAutoToolbarButton("Xóa Log", new Font("Segoe UI", 8F));
            btnOpenBackup.Margin = new Padding(D(4), 0, D(4), 0);
            btnClearLog.Margin = new Padding(0);
            tlpLogBar.Controls.Add(btnOpenBackup, 1, 0);
            tlpLogBar.Controls.Add(btnClearLog, 2, 0);

            _txtLog = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(24, 26, 31),
                ForeColor = Color.FromArgb(220, 228, 235),
                Font = new Font("Consolas", 9F)
            };

            _splitMain.Panel2.Controls.Add(_txtLog);
            _splitMain.Panel2.Controls.Add(pnlLogBar);

            // --- Bottom Status & Progress Strip ---
            _pnlStatus = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = D(28),
                BackColor = Color.FromArgb(234, 240, 248),
                Padding = new Padding(D(14), D(4), D(14), D(4))
            };
            _lblStatus = new Label
            {
                Dock = DockStyle.Fill,
                Text = "Sẵn sàng",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Regular),
                ForeColor = Color.FromArgb(40, 58, 82),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };
            _prgStatus = new ProgressBar
            {
                Dock = DockStyle.Right,
                Width = D(210),
                Visible = false,
                Style = ProgressBarStyle.Continuous
            };
            _pnlStatus.Controls.Add(_lblStatus);
            _pnlStatus.Controls.Add(_prgStatus);

            this.Controls.Add(pnlWorkspace);
            this.Controls.Add(_pnlStatus);
            this.Controls.Add(_pnlOnboard);
            this.Controls.Add(pnlToolbar);
            this.Controls.Add(_pnlTop);

            btnSub1.Click += (s, e) => SetSubnetPreset("192.168.1");
            btnSub254.Click += (s, e) => SetSubnetPreset("192.168.254");
            btnSeq200.Click += (s, e) => { _numStartOctet.Value = 200; _rbAsc.Checked = true; RecalculatePreview(); };
            btnSeq253.Click += (s, e) => { _numStartOctet.Value = 253; _rbDesc.Checked = true; RecalculatePreview(); };
            btnSelectAll.Click += (s, e) => { foreach (var a in _adapters) a.Selected = true; RecalculatePreview(); };
            btnSelectUp.Click += (s, e) => { foreach (var a in _adapters) a.Selected = a.Status == "Up"; RecalculatePreview(); };
            btnUnselectAll.Click += (s, e) => { foreach (var a in _adapters) a.Selected = false; RecalculatePreview(); };
            btnMoveUp.Click += (s, e) => SwapAdapterOrder(-1);
            btnMoveDown.Click += (s, e) => SwapAdapterOrder(1);
            btnBlink.Click += async (s, e) => await BlinkSelectedAdapterAsync();
            btnOpenNcpa.Click += (s, e) => { try { Process.Start("ncpa.cpl"); } catch (Exception ex) { WriteLog("Không mở được ncpa.cpl: " + ex.Message, "WARN"); } };
            btnOpenBackup.Click += (s, e) => { try { Process.Start("explorer.exe", "\"" + _backupDir + "\""); } catch { } };
            btnClearLog.Click += (s, e) => _txtLog.Clear();
            _btnToggleDescCol.Click += (s, e) => ToggleDescColumnWidth();
            _btnRoot200.Click += (s, e) => { _numOnboardOctet.Value = 200; RecalculatePreview(); };
            _btnRoot250.Click += (s, e) => { _numOnboardOctet.Value = 250; RecalculatePreview(); };
            _btnRoot254.Click += (s, e) => { _numOnboardOctet.Value = 254; RecalculatePreview(); };
        }

        private void WireEvents()
        {
            _btnNextPrefix.Click += (s, e) =>
            {
                _txtNamePrefix.Text = GetNextPrefixSuggestion(_txtNamePrefix.Text.Trim(), Array.Empty<string>());
                RecalculatePreview();
            };
            _btnResetDns.Click += (s, e) =>
            {
                _chkSetDns.Checked = true;
                _txtDns1.Text = "8.8.8.8";
                _txtDns2.Text = "8.8.4.4";
                RecalculatePreview();
            };

            _txtSubnetBase.TextChanged += (s, e) => RecalculatePreview();
            _cmbSubnetMask.SelectedIndexChanged += (s, e) => RecalculatePreview();
            _numStartOctet.ValueChanged += (s, e) =>
            {
                if (!_suppressEvents && _numOnboardOctet != null)
                {
                    _suppressEvents = true;
                    _numOnboardOctet.Value = _numStartOctet.Value;
                    _suppressEvents = false;
                }
                RecalculatePreview();
            };
            _rbAsc.CheckedChanged += (s, e) => RecalculatePreview();
            _rbDesc.CheckedChanged += (s, e) => RecalculatePreview();
            _chkRename.CheckedChanged += (s, e) => RecalculatePreview();
            _txtNamePrefix.TextChanged += (s, e) => RecalculatePreview();
            _cmbGwMode.SelectedIndexChanged += (s, e) => { if (!_suppressEvents) RecalculatePreview(); };
            _txtGw1.TextChanged += (s, e) => RecalculatePreview();
            _txtGw2.TextChanged += (s, e) => RecalculatePreview();
            _chkSetDns.CheckedChanged += (s, e) => RecalculatePreview();
            _txtDns1.TextChanged += (s, e) => RecalculatePreview();
            _txtDns2.TextChanged += (s, e) => RecalculatePreview();

            _chkOnboardRoot.CheckedChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                if (_chkOnboardRoot.Checked) EnsureSelectedOnboardRootChecked();
                RecalculatePreview();
            };
            _cmbOnboardCard.SelectedIndexChanged += (s, e) =>
            {
                if (_suppressEvents) return;
                if (_chkOnboardRoot.Checked) EnsureSelectedOnboardRootChecked();
                RecalculatePreview();
            };
            _numOnboardOctet.ValueChanged += (s, e) => RecalculatePreview();
            _txtOnboardPrefix.TextChanged += (s, e) => RecalculatePreview();

            _chkShowVirtual.CheckedChanged += async (s, e) => await RefreshAdaptersAsync();
            _btnRefresh.Click += async (s, e) => await RefreshAdaptersAsync();
            _btnCheckIp.Click += async (s, e) => await CheckIpConflictsAsync();
            _btnTestPing.Click += async (s, e) => await TestConnectivityAsync();
            _btnRollback.Click += async (s, e) => await RollbackLastBackupAsync();
            _btnApply.Click += async (s, e) => await ApplyConfigurationAsync();

            _dgv.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (_dgv.IsCurrentCellDirty && _dgv.CurrentCell != null)
                {
                    string colName = _dgv.Columns[_dgv.CurrentCell.ColumnIndex].Name;
                    if (colName == "colSelect" || colName == "colGwRole")
                        _dgv.CommitEdit(DataGridViewDataErrorContexts.Commit);
                }
            };

            _dgv.CellValueChanged += (s, e) =>
            {
                if (_suppressEvents || e.RowIndex < 0) return;
                string colName = _dgv.Columns[e.ColumnIndex].Name;
                SyncGridEditsToItems();
                if (colName == "colSelect")
                {
                    RecalculatePreview();
                }
                else if (colName == "colGwRole")
                {
                    _suppressEvents = true;
                    _cmbGwMode.SelectedIndex = 4;
                    _suppressEvents = false;
                    var it = _adapters[e.RowIndex];
                    it.NewGateway = ResolveGatewayForRow(it.GwRole, _txtGw1.Text, _txtGw2.Text);
                    _dgv.Rows[e.RowIndex].Cells["colNewGW"].Value = it.NewGateway;
                }
            };

            _dgv.DataError += (s, e) => { e.ThrowException = false; };
            _dgv.CellMouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Right && e.RowIndex >= 0 && !_isBusy)
                {
                    _dgv.ClearSelection();
                    _dgv.Rows[e.RowIndex].Selected = true;
                    _dgv.CurrentCell = _dgv.Rows[e.RowIndex].Cells[1];
                    _ctxGrid?.Show(Cursor.Position);
                }
            };

            this.Load += (s, e) =>
            {
                CenterOnScreen(Screen.FromPoint(Cursor.Position).WorkingArea);
            };

            this.FormClosing += (s, e) =>
            {
                if (_isCriticalBusy)
                {
                    e.Cancel = true;
                    MessageBox.Show("Đang thực thi cấu hình mạng, vui lòng đợi hoàn tất rồi đóng cửa sổ.", "Đang xử lý", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            this.Shown += async (s, e) =>
            {
                int desiredLogH = D(155);
                if (_splitMain.Height > _splitMain.Panel1MinSize + _splitMain.Panel2MinSize + D(12))
                    _splitMain.SplitterDistance = Math.Max(_splitMain.Panel1MinSize, _splitMain.Height - desiredLogH);

                await RefreshAdaptersAsync();
                _txtNamePrefix.Text = GetNextPrefixSuggestion(_savedCfg.LastPrefix, _adapters.Select(a => a.Name).ToArray());
                RecalculatePreview();
                WriteLog("BatchIP Server v1.3 (C# Native) sẵn sàng. Tiền tố lần này: '" + _txtNamePrefix.Text + "'", "INFO");
            };
        }

        private void CenterOnScreen(Rectangle workArea)
        {
            int x = workArea.X + Math.Max(0, (workArea.Width - this.Width) / 2);
            int y = workArea.Y + Math.Max(0, (workArea.Height - this.Height) / 2);
            this.Location = new Point(x, y);
        }

        private void SetSubnetPreset(string newBase)
        {
            _txtSubnetBase.Text = newBase;
            var m = Regex.Match(_txtGw1.Text.Trim(), @"^192\.168\.\d+\.(\d+)$");
            if (m.Success)
                _txtGw1.Text = newBase + "." + m.Groups[1].Value;
            RecalculatePreview();
        }

        private async Task RefreshAdaptersAsync()
        {
            if (_isBusy) return;
            SetBusy(true, "Đang quét danh sách card mạng...");
            try
            {
                await ReloadAdaptersCoreAsync();
            }
            catch (Exception ex)
            {
                WriteLog("Lỗi tải danh sách card mạng: " + ex.Message, "ERROR");
            }
            finally
            {
                SetBusy(false, "Sẵn sàng");
            }
        }

        private async Task ReloadAdaptersCoreAsync()
        {
            ReportProgress("Đang quét danh sách card mạng...", 0, 0);
            bool includeVirtual = _chkShowVirtual.Checked;
            var loaded = await Task.Run(() => _net.LoadAdapters(includeVirtual));
            _adapters.Clear();
            _adapters.AddRange(loaded);
            PopulateOnboardCardCombo();
            RecalculatePreview();
            var onboardDetails = UpdateOnboardNotification();
            WriteLog("Đã tải " + _adapters.Count + " card mạng.", "INFO");
            foreach (string ob in onboardDetails)
                WriteLog("Phát hiện Card Onboard: " + ob + " (Hãy tự đổi tên nếu cần)", "ONBOARD");
            if (onboardDetails.Count == 0)
                WriteLog("Không phát hiện card Onboard nào.", "INFO");
        }

        private List<string> UpdateOnboardNotification()
        {
            var onboard = _adapters.Where(a => a.IsOnboard).ToList();
            if (onboard.Count > 0)
            {
                string shortList = string.Join(" | ", onboard.Select(o => o.Name + " (" + o.CurrentIPText + ")"));
                _lblOnboardAlert.Text = "PHÁT HIỆN " + onboard.Count + " CARD ONBOARD: " + shortList + "  —  Bạn có thể bấm [Mở Network Connections] để tự đổi tên.";
                _pnlOnboard.BackColor = Color.FromArgb(255, 244, 206);
                _lblOnboardAlert.ForeColor = Color.FromArgb(133, 77, 14);
                return onboard.Select(o => o.Name + " [" + o.Description + "] (IP: " + o.CurrentIPText + " | MAC: " + o.MacAddress + ")").ToList();
            }

            _lblOnboardAlert.Text = "CARD ONBOARD: Không phát hiện card Onboard (tất cả đang nhận diện là card rời PCIe).";
            _pnlOnboard.BackColor = Color.FromArgb(234, 241, 250);
            _lblOnboardAlert.ForeColor = Color.FromArgb(40, 70, 110);
            return new List<string>();
        }

        private void PopulateOnboardCardCombo()
        {
            if (_cmbOnboardCard == null) return;
            int prevIdx = (_cmbOnboardCard.SelectedItem is AdapterChoiceItem prev) ? prev.InterfaceIndex : -1;

            _suppressEvents = true;
            try
            {
                _cmbOnboardCard.Items.Clear();
                var ordered = _adapters
                    .OrderByDescending(a => a.IsOnboard)
                    .ThenBy(a => a.Status == "Up" ? 0 : 1)
                    .ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                foreach (var a in ordered)
                {
                    string tag = a.IsOnboard ? "[ONBOARD] " : "[Card rời] ";
                    _cmbOnboardCard.Items.Add(new AdapterChoiceItem
                    {
                        InterfaceIndex = a.InterfaceIndex,
                        Display = tag + a.Name + " (" + a.CurrentIPText + ")"
                    });
                }

                if (_cmbOnboardCard.Items.Count == 0) return;

                int targetIdx = -1;
                if (prevIdx > 0)
                {
                    for (int i = 0; i < _cmbOnboardCard.Items.Count; i++)
                    {
                        if (((AdapterChoiceItem)_cmbOnboardCard.Items[i]).InterfaceIndex == prevIdx)
                        {
                            targetIdx = i;
                            break;
                        }
                    }
                }
                if (targetIdx < 0)
                {
                    var preferred = _adapters.FirstOrDefault(a => a.IsOnboard && a.Status == "Up")
                        ?? _adapters.FirstOrDefault(a => a.IsOnboard)
                        ?? _adapters.FirstOrDefault(a => a.Status == "Up")
                        ?? _adapters.FirstOrDefault();
                    if (preferred != null)
                    {
                        for (int i = 0; i < _cmbOnboardCard.Items.Count; i++)
                        {
                            if (((AdapterChoiceItem)_cmbOnboardCard.Items[i]).InterfaceIndex == preferred.InterfaceIndex)
                            {
                                targetIdx = i;
                                break;
                            }
                        }
                    }
                }
                _cmbOnboardCard.SelectedIndex = targetIdx >= 0 ? targetIdx : 0;
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        private int GetSelectedOnboardRootIndex()
        {
            if (_chkOnboardRoot == null || !_chkOnboardRoot.Checked || _cmbOnboardCard == null)
                return -1;
            return (_cmbOnboardCard.SelectedItem is AdapterChoiceItem item) ? item.InterfaceIndex : -1;
        }

        private void EnsureSelectedOnboardRootChecked()
        {
            int idx = GetSelectedOnboardRootIndex();
            if (idx <= 0) return;
            var card = _adapters.FirstOrDefault(a => a.InterfaceIndex == idx);
            if (card != null) card.Selected = true;
        }

        private void ToggleDescColumnWidth()
        {
            var col = _dgv?.Columns["colDesc"];
            if (col == null) return;
            _isDescCollapsed = !_isDescCollapsed;
            col.Width = _isDescCollapsed ? D(80) : D(240);
            _btnToggleDescCol.Text = _isDescCollapsed ? "Mở rộng NIC" : "Thu gọn NIC";
        }

        private void RecalculatePreview()
        {
            if (_suppressEvents) return;
            UpdateInputStates();

            if (_adapters.Count == 0)
            {
                UpdateSummaryBadge();
                return;
            }

            string baseSub = NetworkService.NormalizeSubnetPrefix(_txtSubnetBase.Text);
            int prefixLen = GetPrefixLengthFromCombo(_cmbSubnetMask.Text);
            int startOctet = (int)_numStartOctet.Value;
            int step = _rbDesc.Checked ? -1 : 1;
            bool renameOn = _chkRename.Checked;
            string namePrefix = _txtNamePrefix.Text.Trim();
            string gw1 = _txtGw1.Text.Trim();
            string gw2 = _txtGw2.Text.Trim();
            int gwModeIdx = _cmbGwMode.SelectedIndex;

            int rootIfIndex = GetSelectedOnboardRootIndex();
            int rootOctet = (int)_numOnboardOctet.Value;
            string obPrefix = _txtOnboardPrefix.Text.Trim();

            string dnsText = "(Giữ nguyên)";
            if (_chkSetDns.Checked)
            {
                var d = new[] { _txtDns1.Text.Trim(), _txtDns2.Text.Trim() }.Where(x => !string.IsNullOrWhiteSpace(x));
                dnsText = string.Join(", ", d);
            }

            foreach (var item in _adapters)
                item.IsServerRoot = false;

            var rootAdapter = (rootIfIndex > 0)
                ? _adapters.FirstOrDefault(a => a.InterfaceIndex == rootIfIndex && a.Selected)
                : null;

            if (rootAdapter != null)
            {
                rootAdapter.IsServerRoot = true;
                rootAdapter.NewIP = (baseSub != null) ? (baseSub + "." + rootOctet) : "NGOÀI DẢI (1-254)";
                rootAdapter.PrefixLength = prefixLen;
                rootAdapter.NewName = (renameOn && !string.IsNullOrWhiteSpace(obPrefix))
                    ? (obPrefix + rootOctet)
                    : rootAdapter.Name;
                if (gwModeIdx != 4)
                    rootAdapter.GwRole = "Gateway 1";
                rootAdapter.NewGateway = ResolveGatewayForRow(rootAdapter.GwRole, gw1, gw2);
                rootAdapter.NewDNS = dnsText;
            }

            int otherCount = _adapters.Count(a => a.Selected && a != rootAdapter);
            int otherPos = 0;
            int nextOctet = startOctet;

            foreach (var item in _adapters)
            {
                if (!item.Selected)
                {
                    item.NewIP = "";
                    item.NewName = item.Name;
                    item.NewGateway = "";
                    item.NewDNS = "";
                    continue;
                }

                if (item == rootAdapter)
                    continue;

                while (rootAdapter != null && nextOctet == rootOctet)
                    nextOctet += step;

                int octet = nextOctet;
                nextOctet += step;

                item.NewIP = (octet >= 1 && octet <= 254 && baseSub != null) ? (baseSub + "." + octet) : "NGOÀI DẢI (1-254)";
                item.PrefixLength = prefixLen;
                item.NewName = (renameOn && !string.IsNullOrWhiteSpace(namePrefix) && octet >= 1 && octet <= 254)
                    ? (namePrefix + octet)
                    : item.Name;

                switch (gwModeIdx)
                {
                    case 0: item.GwRole = "Gateway 1"; break;
                    case 1: item.GwRole = (rootAdapter == null && otherPos == 0) ? "Gateway 1" : "Không"; break;
                    case 2:
                        int half = (int)Math.Ceiling(otherCount / 2.0);
                        item.GwRole = otherPos < half ? "Gateway 1" : "Gateway 2";
                        break;
                    case 3:
                        item.GwRole = (otherPos % 2 == 0) ? "Gateway 1" : "Gateway 2";
                        break;
                }

                item.NewGateway = ResolveGatewayForRow(item.GwRole, gw1, gw2);
                item.NewDNS = dnsText;
                otherPos++;
            }

            SyncItemsToGrid();
            UpdateSummaryBadge();
        }

        private void SyncItemsToGrid()
        {
            _suppressEvents = true;
            try
            {
                int prevIdx = _dgv.CurrentCell != null ? _dgv.CurrentCell.RowIndex : -1;
                _dgv.Rows.Clear();

                foreach (var item in _adapters)
                {
                    bool isSlowLink = item.Status == "Up" && item.SpeedBps > 0 && item.SpeedBps < 1000000000L;
                    string statusColText = isSlowLink
                        ? (item.Status + " · " + item.LinkSpeedText + " ⚠")
                        : (item.Status + " · " + item.LinkSpeedText);

                    int rowIdx = _dgv.Rows.Add(
                        item.Selected,
                        item.Name,
                        item.IsServerRoot ? (item.IsOnboard ? "GỐC · ONBOARD" : "GỐC (CCU)") : (item.IsOnboard ? "ONBOARD" : "Card rời"),
                        statusColText,
                        item.Description,
                        item.CurrentIPText,
                        item.NewName,
                        item.NewIP,
                        item.PrefixLength.ToString(),
                        item.GwRole,
                        item.NewGateway,
                        item.Metric,
                        item.NewDNS
                    );

                    var row = _dgv.Rows[rowIdx];
                    row.Cells["colDesc"].ToolTipText = item.Description + "\r\nMAC: " + item.MacAddress + "\r\nBus: " + item.BusNumber;

                    if (isSlowLink)
                    {
                        row.Cells["colInfo"].Style.BackColor = Color.FromArgb(255, 244, 214);
                        row.Cells["colInfo"].Style.ForeColor = Color.FromArgb(194, 91, 0);
                        row.Cells["colInfo"].Style.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
                        row.Cells["colInfo"].ToolTipText = "CẢNH BÁO RỚT CÁP: Đàm phán " + item.LinkSpeedText + " (< 1 Gbps). Hãy kiểm tra dây mạng, đầu RJ45 hoặc cổng Switch!";
                    }
                    else if (item.Status == "Up")
                    {
                        row.Cells["colInfo"].Style.ForeColor = Color.FromArgb(16, 124, 16);
                        row.Cells["colInfo"].Style.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
                        row.Cells["colInfo"].ToolTipText = "Đạt chuẩn tốc độ cao (" + item.LinkSpeedText + ")";
                    }
                    else
                    {
                        row.Cells["colInfo"].Style.ForeColor = Color.Gray;
                        row.Cells["colInfo"].ToolTipText = "Card đang " + item.Status;
                    }

                    if (item.IsServerRoot)
                    {
                        row.Cells["colType"].Style.BackColor = Color.FromArgb(219, 234, 254);
                        row.Cells["colType"].Style.ForeColor = Color.FromArgb(0, 82, 164);
                        row.Cells["colType"].Style.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
                    }
                    else if (item.IsOnboard)
                    {
                        row.Cells["colType"].Style.BackColor = Color.FromArgb(255, 244, 206);
                        row.Cells["colType"].Style.ForeColor = Color.FromArgb(154, 91, 0);
                        row.Cells["colType"].Style.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
                    }
                    else
                    {
                        row.Cells["colType"].Style.ForeColor = Color.FromArgb(90, 98, 110);
                    }

                    row.DefaultCellStyle.BackColor = item.Selected ? Color.FromArgb(238, 246, 255) : Color.White;

                    if (item.NewIP.StartsWith("NGOÀI DẢI", StringComparison.Ordinal))
                    {
                        row.Cells["colNewIP"].Style.ForeColor = Color.FromArgb(196, 43, 28);
                        row.Cells["colNewIP"].Style.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
                    }
                }

                if (prevIdx >= 0 && prevIdx < _dgv.Rows.Count)
                {
                    _dgv.ClearSelection();
                    _dgv.Rows[prevIdx].Selected = true;
                }
            }
            finally
            {
                _suppressEvents = false;
            }
        }

        private void SyncGridEditsToItems()
        {
            if (_suppressEvents) return;
            for (int i = 0; i < _dgv.Rows.Count; i++)
            {
                var row = _dgv.Rows[i];
                var item = _adapters[i];
                item.Selected = Convert.ToBoolean(row.Cells["colSelect"].Value);
                item.NewName = Convert.ToString(row.Cells["colNewName"].Value) ?? "";
                item.NewIP = Convert.ToString(row.Cells["colNewIP"].Value) ?? "";
                if (int.TryParse(Convert.ToString(row.Cells["colPrefix"].Value), out int pLen) && pLen >= 1 && pLen <= 32)
                    item.PrefixLength = pLen;
                item.GwRole = Convert.ToString(row.Cells["colGwRole"].Value) ?? "Gateway 1";
                item.Metric = Convert.ToString(row.Cells["colMetric"].Value) ?? "Tự động";
                if (_cmbGwMode.SelectedIndex == 4)
                {
                    item.NewGateway = ResolveGatewayForRow(item.GwRole, _txtGw1.Text, _txtGw2.Text);
                    row.Cells["colNewGW"].Value = item.NewGateway;
                }
            }
            UpdateSummaryBadge();
        }

        private void UpdateSummaryBadge()
        {
            var sel = _adapters.Where(a => a.Selected).ToList();
            if (sel.Count == 0)
            {
                _lblSummary.Text = "Đã chọn: 0 / " + _adapters.Count + " card";
                _lblSummary.ForeColor = _clrTextMuted;
            }
            else
            {
                var others = sel.Where(a => !a.IsServerRoot).ToList();
                string range = others.Count == 0
                    ? sel[0].NewIP
                    : (others.Count == 1 ? others[0].NewIP : (others[0].NewIP + " -> " + others[others.Count - 1].NewIP));
                var rootCard = sel.FirstOrDefault(a => a.IsServerRoot);
                string rootText = rootCard != null ? ("  |  IP gốc: " + rootCard.NewIP) : "";
                _lblSummary.Text = "Đã chọn: " + sel.Count + " / " + _adapters.Count + " card  |  Dải IP: " + range + rootText;
                _lblSummary.ForeColor = _clrPrimary;
            }
        }

        private void UpdateInputStates()
        {
            _txtNamePrefix.Enabled = _chkRename.Checked;
            _btnNextPrefix.Enabled = _chkRename.Checked;
            _txtDns1.Enabled = _chkSetDns.Checked;
            _txtDns2.Enabled = _chkSetDns.Checked;
            _btnResetDns.Enabled = _chkSetDns.Checked;

            bool rootOn = _chkOnboardRoot != null && _chkOnboardRoot.Checked;
            if (_cmbOnboardCard != null) _cmbOnboardCard.Enabled = rootOn;
            if (_numOnboardOctet != null) _numOnboardOctet.Enabled = rootOn;
            if (_btnRoot200 != null) _btnRoot200.Enabled = rootOn;
            if (_btnRoot250 != null) _btnRoot250.Enabled = rootOn;
            if (_btnRoot254 != null) _btnRoot254.Enabled = rootOn;
            if (_txtOnboardPrefix != null) _txtOnboardPrefix.Enabled = rootOn && _chkRename.Checked;
        }

        private void SwapAdapterOrder(int direction)
        {
            if (_dgv.SelectedRows.Count == 0)
            {
                MessageBox.Show("Hãy chọn 1 dòng card mạng để di chuyển.", "Thông báo");
                return;
            }
            int idx = _dgv.SelectedRows[0].Index;
            int newIdx = idx + direction;
            if (newIdx < 0 || newIdx >= _adapters.Count) return;

            var tmp = _adapters[idx];
            _adapters[idx] = _adapters[newIdx];
            _adapters[newIdx] = tmp;

            RecalculatePreview();
            _dgv.ClearSelection();
            _dgv.Rows[newIdx].Selected = true;
            _dgv.CurrentCell = _dgv.Rows[newIdx].Cells[1];
        }

        private async Task CheckIpConflictsAsync()
        {
            if (_isBusy) return;
            SyncGridEditsToItems();
            var selected = _adapters.Where(a => a.Selected).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("Chưa chọn card mạng nào.", "Kiểm tra IP");
                return;
            }

            SetBusy(true, "Đang ping kiểm tra trùng IP...", 0, selected.Count);
            _btnCheckIp.Text = "Đang Ping...";
            try
            {
                var conflicts = await _net.CheckIpConflictsAsync(
                    selected,
                    WriteLog,
                    (cur, tot, txt) => ReportProgress(txt, cur, tot));

                SetBusy(false, "Kiểm tra trùng IP hoàn tất");
                if (conflicts.Count > 0)
                    MessageBox.Show("Phát hiện xung đột / lỗi IP:\r\n\r\n" + string.Join("\r\n", conflicts), "Cảnh báo trùng IP", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                else
                    MessageBox.Show("Tất cả " + selected.Count + " IP dự kiến đều trống, không phát hiện thiết bị nào đang chiếm dụng.", "Kiểm tra IP thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                WriteLog("Lỗi kiểm tra trùng IP: " + ex.Message, "ERROR");
                SetBusy(false, "Lỗi kiểm tra trùng IP");
                MessageBox.Show("Lỗi kiểm tra IP: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _btnCheckIp.Text = "Check trùng IP";
                if (_isBusy) SetBusy(false, "Sẵn sàng");
            }
        }

        private async Task ApplyConfigurationAsync()
        {
            if (_isBusy) return;
            SyncGridEditsToItems();
            var selected = _adapters.Where(a => a.Selected).ToList();
            if (selected.Count == 0)
            {
                MessageBox.Show("Vui lòng tick chọn ít nhất 1 card mạng.", "Thông báo");
                return;
            }

            var usedIps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var it in selected)
            {
                string ip = (it.NewIP ?? "").Trim();
                if (!NetworkService.IsValidIPv4(ip))
                {
                    MessageBox.Show("IP không hợp lệ cho card '" + it.Name + "': " + ip, "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                if (!usedIps.Add(ip))
                {
                    MessageBox.Show("Có 2 card bị trùng IP dự kiến: " + ip, "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                if (_chkRename.Checked)
                {
                    string tName = (it.NewName ?? "").Trim();
                    if (string.IsNullOrWhiteSpace(tName))
                    {
                        MessageBox.Show("Tên mới cho card '" + it.Name + "' không được để trống.", "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    if (!usedNames.Add(tName))
                    {
                        MessageBox.Show("Có 2 card bị trùng tên mới: " + tName, "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                }
                if (!string.IsNullOrWhiteSpace(it.NewGateway) && !NetworkService.IsValidIPv4(it.NewGateway))
                {
                    MessageBox.Show("Gateway không hợp lệ cho card '" + it.Name + "': " + it.NewGateway, "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }

            var dnsServers = new List<string>();
            if (_chkSetDns.Checked)
            {
                foreach (string d in new[] { _txtDns1.Text.Trim(), _txtDns2.Text.Trim() })
                {
                    if (!string.IsNullOrWhiteSpace(d))
                    {
                        if (!NetworkService.IsValidIPv4(d))
                        {
                            MessageBox.Show("DNS không hợp lệ: " + d, "Lỗi dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            return;
                        }
                        dnsServers.Add(d);
                    }
                }
            }

            string summary = string.Join("\r\n", selected.Select(it =>
            {
                string gwStr = string.IsNullOrWhiteSpace(it.NewGateway) ? "Không Gateway" : ("Gateway " + it.NewGateway);
                string nmStr = _chkRename.Checked ? (" -> [" + it.NewName + "]") : "";
                string onStr = it.IsServerRoot
                    ? " [IP GỐC SERVER]"
                    : (it.IsOnboard ? " [CARD ONBOARD]" : "");
                return " - " + it.Name + nmStr + " : " + it.NewIP + "/" + it.PrefixLength + " (" + gwStr + ")" + onStr;
            }));

            var optsList = new List<string>();
            if (_chkClearOld.Checked) optsList.Add("Xóa IP & Gateway cũ");
            if (_chkDisableNetbios.Checked) optsList.Add("Tắt NetBIOS");
            if (_chkDisableFileShare.Checked) optsList.Add("Tắt File & Printer Sharing");
            if (_chkDisableQoS.Checked) optsList.Add("Tắt QoS Packet Scheduler");
            if (_chkDisableIPv6.Checked) optsList.Add("Tắt IPv6");
            if (_chkDisablePowerSave.Checked) optsList.Add("Tắt tiết kiệm điện NIC");
            if (_chkEnableIcmpFirewall.Checked) optsList.Add("Mở Ping (ICMPv4) trên Windows Firewall");
            string optText = optsList.Count > 0 ? string.Join(", ", optsList) : "Không";
            string dnsSummary = dnsServers.Count > 0 ? string.Join(", ", dnsServers) : "Giữ nguyên";

            var confirm = MessageBox.Show(
                "Xác nhận áp dụng cho " + selected.Count + " card mạng:\r\n\r\n" + summary + "\r\n\r\nDNS: " + dnsSummary + "\r\nTùy chọn: " + optText,
                "Xác nhận cấu hình",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            bool renameChecked = _chkRename.Checked;
            var allSnapshot = _adapters.ToList();
            var selectedSnapshot = selected.ToList();
            var options = new ApplyOptions
            {
                RenameEnabled = renameChecked,
                SetDns = _chkSetDns.Checked,
                DnsServers = dnsServers,
                ClearOldIpAndGw = _chkClearOld.Checked,
                DisableNetbios = _chkDisableNetbios.Checked,
                DisableFileSharing = _chkDisableFileShare.Checked,
                DisableQoS = _chkDisableQoS.Checked,
                DisableIPv6 = _chkDisableIPv6.Checked,
                DisablePowerSave = _chkDisablePowerSave.Checked,
                EnableIcmpFirewall = _chkEnableIcmpFirewall.Checked
            };
            var cfg = new AppConfig
            {
                LastPrefix = renameChecked ? _txtNamePrefix.Text.Trim() : "",
                SubnetBase = _txtSubnetBase.Text.Trim(),
                SubnetMask = _cmbSubnetMask.Text,
                StartOctet = (int)_numStartOctet.Value,
                Direction = _rbDesc.Checked ? "Down" : "Up",
                Gateway1 = _txtGw1.Text.Trim(),
                Gateway2 = _txtGw2.Text.Trim(),
                Dns1 = _txtDns1.Text.Trim(),
                Dns2 = _txtDns2.Text.Trim(),
                OnboardRootEnabled = _chkOnboardRoot != null && _chkOnboardRoot.Checked,
                OnboardRootOctet = _numOnboardOctet != null ? (int)_numOnboardOctet.Value : 200,
                OnboardRootPrefix = _txtOnboardPrefix != null ? _txtOnboardPrefix.Text.Trim() : "on"
            };

            SetBusy(true, "Đang sao lưu và áp dụng cấu hình...", 0, selectedSnapshot.Count, critical: true);
            _btnApply.Text = "ĐANG ÁP DỤNG...";

            try
            {
                string backupFile = await Task.Run(() => _net.SaveBackup(_backupDir, selectedSnapshot));
                WriteLog("Đã sao lưu cấu hình cũ vào: " + backupFile, "INFO");

                var result = await Task.Run(() => _net.ApplyConfiguration(
                    allSnapshot,
                    selectedSnapshot,
                    options,
                    WriteLog,
                    (cur, tot, txt) => ReportProgress(txt, cur, tot)));

                await Task.Run(() => _net.SaveConfig(_configPath, cfg));

                await ReloadAdaptersCoreAsync();
                if (renameChecked && result.okCount > 0)
                {
                    _txtNamePrefix.Text = GetNextPrefixSuggestion(cfg.LastPrefix, Array.Empty<string>());
                    RecalculatePreview();
                }

                string pingSummary = "";
                if (result.okCount > 0)
                {
                    ReportProgress("Đang chờ ổn định mạng & test Ping Gateway / 8.8.8.8...", 0, 0);
                    await Task.Delay(1200);

                    var appliedTargets = BuildAppliedPingTargets(selectedSnapshot);
                    var pingResults = await _net.TestConnectivityAsync(appliedTargets, 2, 1000, WriteLog);
                    pingSummary = "\r\n\r\n[KIỂM TRA PING SAU CẤU HÌNH]:\r\n" + FormatPingSummary(pingResults);
                }

                string onboardMsg = result.onboardNotices.Count > 0
                    ? "\r\n\r\n[THÔNG BÁO CARD ONBOARD] (Bạn hãy tự đổi tên nếu cần):\r\n" + string.Join("\r\n", result.onboardNotices)
                    : "";

                SetBusy(false, "Áp dụng hoàn tất (" + result.okCount + " OK, " + result.errCount + " lỗi)");
                MessageBox.Show(
                    "Hoàn tất! Thành công: " + result.okCount + " card | Lỗi: " + result.errCount + " card.\r\nFile sao lưu: " + backupFile + pingSummary + onboardMsg,
                    "Kết quả cấu hình",
                    MessageBoxButtons.OK,
                    result.errCount == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                WriteLog("LỖI TỔNG THỂ: " + ex.Message, "ERROR");
                SetBusy(false, "Lỗi cấu hình");
                MessageBox.Show("Có lỗi xảy ra: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _btnApply.Text = "ÁP DỤNG";
                if (_isBusy) SetBusy(false, "Sẵn sàng");
            }
        }

        private async Task RollbackLastBackupAsync()
        {
            if (_isBusy) return;
            var backups = _net.ListBackups(_backupDir);
            if (backups.Count == 0)
            {
                MessageBox.Show("Chưa có file sao lưu nào để khôi phục.", "Rollback");
                return;
            }

            var chosen = ShowBackupPickerDialog(backups);
            if (chosen == null) return;

            if (MessageBox.Show(
                    "Khôi phục lại cấu hình từ mốc " + chosen.Timestamp.ToString("dd/MM/yyyy HH:mm:ss") +
                    " (" + chosen.AdapterCount + " card)?\r\nFile: " + chosen.FileName,
                    "Xác nhận Rollback",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            SetBusy(true, "Đang khôi phục cấu hình (Rollback)...", 0, chosen.AdapterCount, critical: true);
            try
            {
                await Task.Run(() => _net.RollbackFromFile(chosen.FilePath, WriteLog, (cur, tot, txt) => ReportProgress(txt, cur, tot)));
                await ReloadAdaptersCoreAsync();
                SetBusy(false, "Đã khôi phục mốc " + chosen.Timestamp.ToString("dd/MM/yyyy HH:mm:ss"));
                MessageBox.Show("Đã khôi phục cấu hình từ mốc:\r\n" + chosen.FileName, "Rollback thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                WriteLog("Lỗi Rollback: " + ex.Message, "ERROR");
                SetBusy(false, "Lỗi Rollback");
                MessageBox.Show("Lỗi Rollback: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (_isBusy) SetBusy(false, "Sẵn sàng");
            }
        }

        private BackupEntry ShowBackupPickerDialog(List<BackupEntry> backups)
        {
            using (var dlg = new Form())
            {
                dlg.Text = "Chọn mốc sao lưu để khôi phục (Rollback)";
                dlg.Font = new Font("Segoe UI", 9F);
                dlg.BackColor = _clrBgMain;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.MinimizeBox = false;
                dlg.MaximizeBox = false;
                dlg.ShowInTaskbar = false;
                dlg.ClientSize = new Size(D(720), D(440));
                dlg.Padding = new Padding(D(12));

                var lblHint = new Label
                {
                    Text = "Chọn mốc sao lưu muốn khôi phục (mới nhất ở trên cùng):",
                    Dock = DockStyle.Top,
                    Height = D(24),
                    Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                    ForeColor = Color.FromArgb(20, 45, 85),
                    TextAlign = ContentAlignment.MiddleLeft
                };

                var dgvBackups = new DataGridView
                {
                    Dock = DockStyle.Fill,
                    AllowUserToAddRows = false,
                    AllowUserToDeleteRows = false,
                    ReadOnly = true,
                    RowHeadersVisible = false,
                    SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                    MultiSelect = false,
                    BackgroundColor = Color.White,
                    BorderStyle = BorderStyle.FixedSingle,
                    CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                    GridColor = Color.FromArgb(230, 235, 242),
                    EnableHeadersVisualStyles = false,
                    ColumnHeadersHeight = D(30)
                };
                dgvBackups.RowTemplate.Height = D(26);
                dgvBackups.DefaultCellStyle.SelectionBackColor = Color.FromArgb(214, 232, 252);
                dgvBackups.DefaultCellStyle.SelectionForeColor = Color.FromArgb(18, 28, 42);
                dgvBackups.ColumnHeadersDefaultCellStyle.BackColor = _clrHeaderBg;
                dgvBackups.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(25, 38, 56);
                dgvBackups.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);

                dgvBackups.Columns.Add(new DataGridViewTextBoxColumn { Name = "colTime", HeaderText = "Thời gian", Width = D(135) });
                dgvBackups.Columns.Add(new DataGridViewTextBoxColumn { Name = "colCount", HeaderText = "Số card", Width = D(68) });
                dgvBackups.Columns.Add(new DataGridViewTextBoxColumn { Name = "colPreview", HeaderText = "Tóm tắt card mạng", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, MinimumWidth = D(220) });
                dgvBackups.Columns.Add(new DataGridViewTextBoxColumn { Name = "colFile", HeaderText = "Tên file", Width = D(185) });

                foreach (var entry in backups)
                {
                    dgvBackups.Rows.Add(
                        entry.Timestamp.ToString("dd/MM/yyyy HH:mm:ss"),
                        entry.AdapterCount.ToString(),
                        entry.PreviewText,
                        entry.FileName);
                }

                var txtDetail = new TextBox
                {
                    Dock = DockStyle.Bottom,
                    Multiline = true,
                    ReadOnly = true,
                    ScrollBars = ScrollBars.Vertical,
                    Height = D(125),
                    BackColor = Color.FromArgb(24, 26, 31),
                    ForeColor = Color.FromArgb(220, 228, 235),
                    Font = new Font("Consolas", 8.5F),
                    BorderStyle = BorderStyle.FixedSingle
                };

                var pnlDetailWrap = new Panel
                {
                    Dock = DockStyle.Bottom,
                    Height = D(152),
                    Padding = new Padding(0, D(8), 0, 0)
                };
                var lblDetail = new Label
                {
                    Text = "Chi tiết cấu hình sẽ khôi phục:",
                    Dock = DockStyle.Top,
                    Height = D(20),
                    Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                    ForeColor = _clrTextMuted
                };
                pnlDetailWrap.Controls.Add(txtDetail);
                pnlDetailWrap.Controls.Add(lblDetail);

                var pnlButtons = new FlowLayoutPanel
                {
                    Dock = DockStyle.Bottom,
                    Height = D(42),
                    FlowDirection = FlowDirection.RightToLeft,
                    Padding = new Padding(0, D(8), 0, 0)
                };

                var btnCancel = MakeFlatButton("Hủy", 0, 0, D(92), D(30), new Font("Segoe UI", 9F));
                var btnOk = MakeFlatButton("Khôi phục mốc này", 0, 0, D(152), D(30), new Font("Segoe UI", 9F, FontStyle.Bold), true);
                btnOk.Margin = new Padding(0, 0, D(8), 0);
                btnOk.DialogResult = DialogResult.OK;
                btnCancel.DialogResult = DialogResult.Cancel;

                pnlButtons.Controls.Add(btnCancel);
                pnlButtons.Controls.Add(btnOk);

                dlg.AcceptButton = btnOk;
                dlg.CancelButton = btnCancel;

                void UpdateDetail()
                {
                    if (dgvBackups.SelectedRows.Count == 0)
                    {
                        txtDetail.Text = "";
                        return;
                    }
                    int idx = dgvBackups.SelectedRows[0].Index;
                    if (idx < 0 || idx >= backups.Count) return;

                    var entry = backups[idx];
                    var lines = entry.Items.Select(it =>
                    {
                        string ip = (it.IPs != null && it.IPs.Count > 0 && !string.IsNullOrWhiteSpace(it.IPs[0]))
                            ? (it.IPs[0] + "/" + it.PrefixLength)
                            : "DHCP";
                        string gw = (it.Gateways != null && it.Gateways.Count > 0) ? string.Join(", ", it.Gateways) : "Không";
                        string dns = (it.DNS != null && it.DNS.Count > 0) ? string.Join(", ", it.DNS) : "DHCP";
                        string flags = "NB=" + (it.NetbiosOption == 2 ? "Off" : "On") +
                                       " | v6=" + (it.IPv6Enabled ? "On" : "Off") +
                                       " | SMB=" + (it.FileShareEnabled ? "On" : "Off") +
                                       " | QoS=" + (it.QoSEnabled ? "On" : "Off");
                        return string.Format("• {0} (#{1}): {2} | GW: {3} | DNS: {4} [{5}]",
                            it.OriginalName, it.InterfaceIndex, ip, gw, dns, flags);
                    });
                    txtDetail.Text = string.Join("\r\n", lines);
                }

                dgvBackups.SelectionChanged += (s, e) => UpdateDetail();
                dgvBackups.CellDoubleClick += (s, e) =>
                {
                    if (e.RowIndex >= 0)
                    {
                        dlg.DialogResult = DialogResult.OK;
                        dlg.Close();
                    }
                };

                dlg.Controls.Add(dgvBackups);
                dlg.Controls.Add(pnlDetailWrap);
                dlg.Controls.Add(pnlButtons);
                dlg.Controls.Add(lblHint);

                if (dgvBackups.Rows.Count > 0)
                {
                    dgvBackups.Rows[0].Selected = true;
                    UpdateDetail();
                }

                if (dlg.ShowDialog(this) != DialogResult.OK || dgvBackups.SelectedRows.Count == 0)
                    return null;

                int selectedIdx = dgvBackups.SelectedRows[0].Index;
                return (selectedIdx >= 0 && selectedIdx < backups.Count) ? backups[selectedIdx] : null;
            }
        }

        private void BuildGridContextMenu()
        {
            _ctxGrid = new ContextMenuStrip(this.components);
            _ctxGrid.Font = new Font("Segoe UI", 9F);

            var mnuSetRoot = new ToolStripMenuItem("Đặt làm Card gốc Server (CCU)");
            mnuSetRoot.Click += (s, e) => SetSelectedAdapterAsServerRoot();

            var mnuBlink = new ToolStripMenuItem("Nháy cổng NIC này");
            mnuBlink.Click += async (s, e) => await BlinkSelectedAdapterAsync();

            var mnuCopyIp = new ToolStripMenuItem("Copy IP hiện tại");
            mnuCopyIp.Click += (s, e) => CopySelectedAdapterField(it => it.CurrentIPText, "IP hiện tại");

            var mnuCopyMac = new ToolStripMenuItem("Copy MAC Address");
            mnuCopyMac.Click += (s, e) => CopySelectedAdapterField(it => it.MacAddress, "MAC Address");

            var mnuDhcp = new ToolStripMenuItem("Chuyển card này về DHCP");
            mnuDhcp.Click += async (s, e) => await ResetSelectedAdapterToDhcpAsync();

            var mnuEnable = new ToolStripMenuItem("Bật card (Enable)");
            mnuEnable.Click += async (s, e) => await ToggleSelectedAdapterPowerAsync(true);

            var mnuDisable = new ToolStripMenuItem("Tắt card (Disable)");
            mnuDisable.Click += async (s, e) => await ToggleSelectedAdapterPowerAsync(false);

            _ctxGrid.Items.AddRange(new ToolStripItem[]
            {
                mnuSetRoot,
                mnuBlink,
                new ToolStripSeparator(),
                mnuCopyIp,
                mnuCopyMac,
                new ToolStripSeparator(),
                mnuDhcp,
                mnuEnable,
                mnuDisable
            });

            _ctxGrid.Opening += (s, e) =>
            {
                var it = GetSelectedGridAdapter();
                if (it == null) { e.Cancel = true; return; }
                mnuCopyIp.Enabled = !string.IsNullOrWhiteSpace(it.CurrentIPText);
                mnuCopyMac.Enabled = !string.IsNullOrWhiteSpace(it.MacAddress);
                mnuEnable.Enabled = it.Status != "Up";
                mnuDisable.Enabled = it.Status == "Up";
            };
        }

        private AdapterItem GetSelectedGridAdapter()
        {
            if (_dgv == null || _dgv.SelectedRows.Count == 0) return null;
            int idx = _dgv.SelectedRows[0].Index;
            return (idx >= 0 && idx < _adapters.Count) ? _adapters[idx] : null;
        }

        private void SetSelectedAdapterAsServerRoot()
        {
            var it = GetSelectedGridAdapter();
            if (it == null || _cmbOnboardCard == null || _chkOnboardRoot == null) return;

            _suppressEvents = true;
            try
            {
                it.Selected = true;
                _chkOnboardRoot.Checked = true;
                for (int i = 0; i < _cmbOnboardCard.Items.Count; i++)
                {
                    if (_cmbOnboardCard.Items[i] is AdapterChoiceItem ch && ch.InterfaceIndex == it.InterfaceIndex)
                    {
                        _cmbOnboardCard.SelectedIndex = i;
                        break;
                    }
                }
            }
            finally
            {
                _suppressEvents = false;
            }
            RecalculatePreview();
            WriteLog("Đã chọn [" + it.Name + "] làm Card gốc Server (CCU).", "INFO");
        }

        private void CopySelectedAdapterField(Func<AdapterItem, string> selector, string label)
        {
            var it = GetSelectedGridAdapter();
            if (it == null) return;
            string val = selector(it);
            if (string.IsNullOrWhiteSpace(val)) return;
            try
            {
                Clipboard.SetText(val);
                WriteLog("Đã copy " + label + " của [" + it.Name + "]: " + val, "INFO");
            }
            catch (Exception ex)
            {
                WriteLog("Lỗi copy Clipboard: " + ex.Message, "WARN");
            }
        }

        private async Task ResetSelectedAdapterToDhcpAsync()
        {
            if (_isBusy) return;
            var it = GetSelectedGridAdapter();
            if (it == null) return;

            if (MessageBox.Show(
                    "Chuyển card '" + it.Name + "' (" + it.CurrentIPText + ") về chế độ DHCP (IP & DNS tự động)?",
                    "Chuyển về DHCP",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            SetBusy(true, "Đang chuyển '" + it.Name + "' về DHCP...", critical: true);
            try
            {
                await Task.Run(() => _net.ResetAdapterToDhcp(it.InterfaceIndex, WriteLog));
                await Task.Delay(1000);
                await ReloadAdaptersCoreAsync();
                SetBusy(false, "Đã chuyển '" + it.Name + "' về DHCP");
            }
            catch (Exception ex)
            {
                WriteLog("Lỗi chuyển DHCP '" + it.Name + "': " + ex.Message, "ERROR");
                SetBusy(false, "Lỗi chuyển DHCP");
                MessageBox.Show("Lỗi chuyển DHCP: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task ToggleSelectedAdapterPowerAsync(bool enable)
        {
            if (_isBusy) return;
            var it = GetSelectedGridAdapter();
            if (it == null) return;

            string actionLabel = enable ? "Bật (Enable)" : "Tắt (Disable)";
            if (MessageBox.Show(
                    actionLabel + " card mạng '" + it.Name + "' (" + it.Description + ")?",
                    actionLabel + " card mạng",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            SetBusy(true, "Đang " + actionLabel.ToLowerInvariant() + " '" + it.Name + "'...");
            try
            {
                await Task.Run(() => _net.SetAdapterEnabled(it.InterfaceIndex, enable));
                WriteLog("Đã " + actionLabel.ToLowerInvariant() + " card '" + it.Name + "'.", "OK");
                await Task.Delay(800);
                await ReloadAdaptersCoreAsync();
            }
            catch (Exception ex)
            {
                WriteLog("Lỗi " + actionLabel.ToLowerInvariant() + " '" + it.Name + "': " + ex.Message, "ERROR");
            }
            finally
            {
                SetBusy(false, "Sẵn sàng");
            }
        }

        private async Task BlinkSelectedAdapterAsync()
        {
            if (_isBusy) return;
            if (_dgv.SelectedRows.Count == 0)
            {
                MessageBox.Show("Hãy chọn 1 card mạng để nháy cổng (Tắt -> Bật lại).", "Thông báo");
                return;
            }
            var it = _adapters[_dgv.SelectedRows[0].Index];
            if (MessageBox.Show("Tắt card '" + it.Name + "' (" + it.Description + ") trong 2 giây rồi bật lại để nhận biết đèn cổng switch?", "Nháy cổng mạng", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            SetBusy(true, "Đang nháy cổng '" + it.Name + "'...");
            try
            {
                WriteLog("Đang nháy cổng '" + it.Name + "'...", "INFO");
                await _net.BlinkAdapterAsync(it.InterfaceIndex);
                await ReloadAdaptersCoreAsync();
                WriteLog("Đã bật lại '" + it.Name + "'.", "OK");
            }
            catch (Exception ex)
            {
                WriteLog("Lỗi nháy cổng '" + it.Name + "': " + ex.Message, "ERROR");
            }
            finally
            {
                SetBusy(false, "Sẵn sàng");
            }
        }

        private async Task TestConnectivityAsync()
        {
            if (_isBusy) return;
            var targets = BuildPingTargets();

            SetBusy(true, "Đang Test Ping Gateway & 8.8.8.8...", 0, 0);
            _btnTestPing.Text = "Đang Ping...";
            try
            {
                WriteLog("--- Bắt đầu Test Ping thông mạng ---", "INFO");
                var results = await _net.TestConnectivityAsync(targets, 3, 1000, WriteLog);

                bool allOk = results.All(r => r.Reachable);
                SetBusy(false, allOk ? "Ping thông mạng: Tất cả đạt" : "Ping hoàn tất (có mục không phản hồi)");
                MessageBox.Show(
                    "Kết quả kiểm tra thông mạng:\r\n\r\n" + FormatPingSummary(results),
                    "Test Ping Gateway & 8.8.8.8",
                    MessageBoxButtons.OK,
                    allOk ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                WriteLog("Lỗi Test Ping: " + ex.Message, "ERROR");
                SetBusy(false, "Lỗi Test Ping");
                MessageBox.Show("Lỗi Test Ping: " + ex.Message, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _btnTestPing.Text = "Test Ping mạng";
                if (_isBusy) SetBusy(false, "Sẵn sàng");
            }
        }

        private List<PingTarget> BuildPingTargets()
        {
            var targets = new List<PingTarget>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void AddTarget(string label, string addr)
            {
                string trimmed = (addr ?? "").Trim();
                if (NetworkService.IsValidIPv4(trimmed) && seen.Add(trimmed))
                    targets.Add(new PingTarget { Label = label, Address = trimmed });
            }

            AddTarget("Gateway 1", _txtGw1.Text);
            AddTarget("Gateway 2", _txtGw2.Text);

            var activeAdapters = _adapters.Any(a => a.Selected)
                ? _adapters.Where(a => a.Selected)
                : _adapters.Where(a => a.Status == "Up");

            foreach (var adapter in activeAdapters)
            {
                foreach (string gw in adapter.CurrentGWs)
                    AddTarget("Gateway đang dùng", gw);
            }

            AddTarget("Internet (8.8.8.8)", "8.8.8.8");
            return targets;
        }

        private static List<PingTarget> BuildAppliedPingTargets(IList<AdapterItem> selectedSnapshot)
        {
            var targets = new List<PingTarget>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int gwIdx = 1;

            foreach (var it in selectedSnapshot)
            {
                string gw = (it.NewGateway ?? "").Trim();
                if (NetworkService.IsValidIPv4(gw) && seen.Add(gw))
                    targets.Add(new PingTarget { Label = "Gateway " + gwIdx++, Address = gw });
            }

            if (seen.Add("8.8.8.8"))
                targets.Add(new PingTarget { Label = "Internet (8.8.8.8)", Address = "8.8.8.8" });

            return targets;
        }

        private static string FormatPingSummary(IList<PingTargetResult> results)
        {
            return string.Join("\r\n", results.Select(r =>
                r.Reachable
                    ? " ✓ " + r.Label + " (" + r.Address + "): THÔNG (" + r.Received + "/" + r.Sent + " gói, TB " + r.AvgMs + "ms, min " + r.MinMs + "ms / max " + r.MaxMs + "ms)"
                    : " ✗ " + r.Label + " (" + r.Address + "): KHÔNG PHẢN HỒI (0/" + r.Sent + " gói - " + r.LastStatus + ")"));
        }

        private void SetBusy(bool busy, string statusText = null, int current = 0, int total = 0, bool critical = false)
        {
            _isBusy = busy;
            _isCriticalBusy = busy && critical;

            if (_pnlTop != null) _pnlTop.Enabled = !busy;
            if (_pnlOnboard != null) _pnlOnboard.Enabled = !busy;
            if (_flwToolbarBtns != null) _flwToolbarBtns.Enabled = !busy;
            if (_dgv != null) _dgv.Enabled = !busy;

            if (!busy)
                UpdateInputStates();

            if (_lblStatus != null && statusText != null)
                _lblStatus.Text = statusText;

            if (_prgStatus != null)
            {
                _prgStatus.Visible = busy;
                if (busy)
                {
                    if (total > 0)
                    {
                        _prgStatus.Style = ProgressBarStyle.Continuous;
                        _prgStatus.Maximum = total;
                        _prgStatus.Value = Math.Max(0, Math.Min(total, current));
                    }
                    else
                    {
                        _prgStatus.Style = ProgressBarStyle.Marquee;
                        _prgStatus.MarqueeAnimationSpeed = 30;
                    }
                }
                else
                {
                    _prgStatus.Style = ProgressBarStyle.Continuous;
                    _prgStatus.Value = 0;
                }
            }
        }

        private void ReportProgress(string statusText, int current, int total)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            if (this.InvokeRequired)
            {
                this.BeginInvoke(new Action(() => ReportProgress(statusText, current, total)));
                return;
            }

            if (_lblStatus != null && !string.IsNullOrEmpty(statusText))
                _lblStatus.Text = statusText;

            if (_prgStatus != null && _prgStatus.Visible)
            {
                if (total > 0)
                {
                    if (_prgStatus.Style != ProgressBarStyle.Continuous)
                        _prgStatus.Style = ProgressBarStyle.Continuous;
                    _prgStatus.Maximum = total;
                    _prgStatus.Value = Math.Max(0, Math.Min(total, current));
                }
                else if (_prgStatus.Style != ProgressBarStyle.Marquee)
                {
                    _prgStatus.Style = ProgressBarStyle.Marquee;
                    _prgStatus.MarqueeAnimationSpeed = 30;
                }
            }
        }

        private void WriteLog(string message, string level)
        {
            if (_txtLog == null || _txtLog.IsDisposed || !this.IsHandleCreated) return;
            if (_txtLog.InvokeRequired)
            {
                _txtLog.BeginInvoke(new Action(() => WriteLog(message, level)));
                return;
            }
            _txtLog.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "][" + level + "] " + message + "\r\n");
            _txtLog.SelectionStart = _txtLog.TextLength;
            _txtLog.ScrollToCaret();
        }

        private static int GetPrefixLengthFromCombo(string text)
        {
            var m = Regex.Match(text ?? "", @"/(\d{1,2})");
            return m.Success && int.TryParse(m.Groups[1].Value, out int p) ? p : 24;
        }

        private static string ResolveGatewayForRow(string role, string gw1, string gw2)
        {
            switch (role)
            {
                case "Gateway 1": return (gw1 ?? "").Trim();
                case "Gateway 2": return (gw2 ?? "").Trim();
                default: return "";
            }
        }

        private static string GetNextPrefixSuggestion(string lastPrefix, string[] existingNames)
        {
            string used = lastPrefix;
            if (string.IsNullOrWhiteSpace(used))
            {
                foreach (string n in existingNames)
                {
                    var m = Regex.Match(n ?? "", @"^([a-zA-Z]+)\d{1,3}(?:on)?$");
                    if (m.Success) { used = m.Groups[1].Value.ToLowerInvariant(); break; }
                }
            }
            if (string.IsNullOrWhiteSpace(used)) return PrefixCycle[0];
            int idx = Array.IndexOf(PrefixCycle, used.ToLowerInvariant());
            return idx >= 0 ? PrefixCycle[(idx + 1) % PrefixCycle.Length] : PrefixCycle[0];
        }

        #region UI Factory Helpers

        private GroupBox CreateCard(string title)
        {
            return new GroupBox
            {
                Text = title,
                Dock = DockStyle.Fill,
                Margin = new Padding(D(4), D(2), D(4), D(2)),
                Padding = new Padding(D(8), D(4), D(8), D(6)),
                BackColor = _clrCardBg,
                ForeColor = Color.FromArgb(20, 45, 85),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold)
            };
        }

        private TableLayoutPanel MakeCardGrid(int rowCount)
        {
            return new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = rowCount,
                Padding = new Padding(D(2), D(4), D(2), D(2))
            };
        }

        private TableLayoutPanel MakeTwoColRow(float p1, float p2, int height)
        {
            var p = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 1, 0, D(3)), Height = height };
            p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, p1));
            p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, p2));
            return p;
        }

        private Label MakeCellLabel(string text, Font font) => new Label
        {
            Text = text,
            Font = font,
            ForeColor = Color.Black,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, D(5), D(8), D(5))
        };

        private Label MakeInlineMuted(string text, Font font) => new Label
        {
            Text = text,
            Font = font,
            ForeColor = _clrTextMuted,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };

        private CheckBox MakeFlowOptionCheck(string text, bool isChecked, Font font) => new CheckBox
        {
            Text = text,
            Font = font,
            ForeColor = Color.Black,
            Checked = isChecked,
            AutoSize = true,
            Margin = new Padding(0, D(1), 0, D(2))
        };

        private Button MakeGridButton(string text, Font font, bool isPrimary = false)
        {
            var btn = new Button
            {
                Text = text,
                Font = font,
                Dock = DockStyle.Fill,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(0)
            };
            ApplyButtonStyle(btn, isPrimary);
            return btn;
        }

        private Button MakeAutoToolbarButton(string text, Font font)
        {
            var btn = new Button
            {
                Text = text,
                Font = font,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(D(6), D(2), D(6), D(2)),
                MinimumSize = new Size(0, D(26)),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, D(6), 0)
            };
            ApplyButtonStyle(btn, false);
            return btn;
        }

        private Button MakeFlatButton(string text, int x, int y, int w, int h, Font font, bool isPrimary = false)
        {
            var btn = new Button
            {
                Text = text,
                Font = font,
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            ApplyButtonStyle(btn, isPrimary);
            return btn;
        }

        private void ApplyButtonStyle(Button btn, bool isPrimary)
        {
            if (isPrimary)
            {
                btn.BackColor = _clrPrimary;
                btn.ForeColor = Color.White;
                btn.FlatAppearance.BorderSize = 0;
                btn.FlatAppearance.MouseOverBackColor = _clrPrimaryHover;
            }
            else
            {
                btn.BackColor = _clrBtnBg;
                btn.ForeColor = Color.FromArgb(30, 36, 44);
                btn.FlatAppearance.BorderColor = _clrBorder;
                btn.FlatAppearance.BorderSize = 1;
                btn.FlatAppearance.MouseOverBackColor = _clrBtnHover;
            }
        }

        #endregion
    }
}
