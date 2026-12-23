using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace IPSwitcher
{
    public class MainForm : Form
    {
        private readonly List<AdapterInfo> adapters = new List<AdapterInfo>();
        private readonly List<Profile> profiles;
        private NotifyIcon trayIcon;
        private ContextMenuStrip trayMenu;

        private ComboBox cmbAdapter;
        private Button btnRefresh;
        private Button btnToggleAdapter;
        private Label lblCurrent;
        private bool? currentAdminEnabled;

        private TextBox txtName;
        private CheckBox chkDhcp;
        private TextBox txtIp;
        private TextBox txtMask;
        private TextBox txtGateway;
        private TextBox txtDns1;
        private TextBox txtDns2;

        private ListBox lstProfiles;
        private Label lblStatus;
        private bool allowExit;

        public MainForm()
        {
            this.profiles = ProfileStore.Load();
            this.Text = "IP 切换器";
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.ClientSize = new Size(470, 585);
            this.Font = new Font("Microsoft YaHei UI", 9F);

            BuildUi();
            BuildTray();
            RefreshAdapters();
            RefreshProfileList();
            if (this.profiles.Count > 0) SelectProfile(this.profiles[0]);
            SetStatus("就绪。双击方案一键切换；Ctrl+D 禁用/启用网卡，Ctrl+E 启用网卡。", false);
        }

        private void BuildUi()
        {
            Control c;

            c = new Label();
            c.Text = "目标网卡：";
            c.Location = new Point(14, 14);
            c.Size = new Size(72, 24);
            this.Controls.Add(c);

            this.cmbAdapter = new ComboBox();
            this.cmbAdapter.DropDownStyle = ComboBoxStyle.DropDownList;
            this.cmbAdapter.Location = new Point(88, 11);
            this.cmbAdapter.Size = new Size(310, 25);
            this.cmbAdapter.SelectedIndexChanged += new EventHandler(cmbAdapter_SelectedIndexChanged);
            this.Controls.Add(this.cmbAdapter);

            this.btnRefresh = new Button();
            this.btnRefresh.Text = "刷新";
            this.btnRefresh.Location = new Point(405, 10);
            this.btnRefresh.Size = new Size(52, 26);
            this.btnRefresh.Click += new EventHandler(btnRefresh_Click);
            this.Controls.Add(this.btnRefresh);

            this.lblCurrent = new Label();
            this.lblCurrent.Location = new Point(14, 42);
            this.lblCurrent.Size = new Size(305, 24);
            this.lblCurrent.ForeColor = Color.Gray;
            this.lblCurrent.AutoEllipsis = true;
            this.Controls.Add(this.lblCurrent);

            this.btnToggleAdapter = new Button();
            this.btnToggleAdapter.Text = "禁用网卡";
            this.btnToggleAdapter.Location = new Point(330, 40);
            this.btnToggleAdapter.Size = new Size(127, 25);
            this.btnToggleAdapter.Click += new EventHandler(btnToggleAdapter_Click);
            this.Controls.Add(this.btnToggleAdapter);

            GroupBox grp = new GroupBox();
            grp.Text = "方案配置";
            grp.Location = new Point(12, 68);
            grp.Size = new Size(446, 252);
            this.Controls.Add(grp);

            AddField(grp, "方案名称", 22, 24, out c);
            this.txtName = (TextBox)c;
            this.txtName.Size = new Size(330, 23);

            this.chkDhcp = new CheckBox();
            this.chkDhcp.Text = "自动获取 IP 地址和 DNS（DHCP）";
            this.chkDhcp.Location = new Point(22, 56);
            this.chkDhcp.Size = new Size(280, 22);
            this.chkDhcp.CheckedChanged += new EventHandler(chkDhcp_CheckedChanged);
            grp.Controls.Add(this.chkDhcp);

            AddField(grp, "IPv4 地址", 22, 88, out c);
            this.txtIp = (TextBox)c;
            AddField(grp, "子网掩码", 22, 118, out c);
            this.txtMask = (TextBox)c;
            AddField(grp, "默认网关", 22, 148, out c);
            this.txtGateway = (TextBox)c;
            AddField(grp, "首选 DNS", 22, 178, out c);
            this.txtDns1 = (TextBox)c;
            AddField(grp, "备用 DNS", 22, 208, out c);
            this.txtDns2 = (TextBox)c;
            this.txtMask.Text = "255.255.255.0";

            Button btnApply = new Button();
            btnApply.Text = "一键应用";
            btnApply.Location = new Point(22, 236);
            btnApply.Size = new Size(96, 28);
            btnApply.Click += new EventHandler(btnApply_Click);
            grp.Controls.Add(btnApply);

            Button btnSave = new Button();
            btnSave.Text = "保存方案";
            btnSave.Location = new Point(128, 236);
            btnSave.Size = new Size(84, 28);
            btnSave.Click += new EventHandler(btnSave_Click);
            grp.Controls.Add(btnSave);

            Button btnSaveAs = new Button();
            btnSaveAs.Text = "另存为";
            btnSaveAs.Location = new Point(220, 236);
            btnSaveAs.Size = new Size(72, 28);
            btnSaveAs.Click += new EventHandler(btnSaveAs_Click);
            grp.Controls.Add(btnSaveAs);

            Button btnDelete = new Button();
            btnDelete.Text = "删除";
            btnDelete.Location = new Point(300, 236);
            btnDelete.Size = new Size(72, 28);
            btnDelete.Click += new EventHandler(btnDelete_Click);
            grp.Controls.Add(btnDelete);

            GroupBox grpList = new GroupBox();
            grpList.Text = "已保存方案（双击即可切换）";
            grpList.Location = new Point(12, 328);
            grpList.Size = new Size(446, 168);
            this.Controls.Add(grpList);

            this.lstProfiles = new ListBox();
            this.lstProfiles.Location = new Point(20, 348);
            this.lstProfiles.Size = new Size(430, 140);
            this.lstProfiles.SelectedIndexChanged += new EventHandler(lstProfiles_SelectedIndexChanged);
            this.lstProfiles.DoubleClick += new EventHandler(lstProfiles_DoubleClick);
            grpList.Controls.Add(this.lstProfiles);

            this.lblStatus = new Label();
            this.lblStatus.Location = new Point(14, 506);
            this.lblStatus.Size = new Size(444, 44);
            this.lblStatus.ForeColor = Color.DimGray;
            this.Controls.Add(this.lblStatus);

            Label lblTip = new Label();
            lblTip.Text = "配置文件：" + ProfileStore.Location;
            lblTip.Location = new Point(14, 555);
            lblTip.Size = new Size(444, 18);
            lblTip.ForeColor = Color.Silver;
            lblTip.AutoEllipsis = true;
            this.Controls.Add(lblTip);
        }

        private void AddField(Control parent, string label, int x, int y, out Control box)
        {
            Label lbl = new Label();
            lbl.Text = label;
            lbl.Location = new Point(x, y + 3);
            lbl.Size = new Size(68, 22);
            parent.Controls.Add(lbl);

            TextBox tb = new TextBox();
            tb.Location = new Point(x + 74, y);
            tb.Size = new Size(220, 23);
            parent.Controls.Add(tb);
            box = tb;
        }

        private void BuildTray()
        {
            this.trayMenu = new ContextMenuStrip();
            this.trayIcon = new NotifyIcon();
            this.trayIcon.Icon = SystemIcons.Application;
            this.trayIcon.Text = "IP 切换器";
            this.trayIcon.Visible = true;
            this.trayIcon.ContextMenuStrip = this.trayMenu;
            this.trayIcon.DoubleClick += new EventHandler(trayIcon_DoubleClick);
            RebuildTrayMenu();
        }

        private void RebuildTrayMenu()
        {
            this.trayMenu.Items.Clear();
            ToolStripItem show = this.trayMenu.Items.Add("显示主窗口");
            show.Click += new EventHandler(show_Click);
            this.trayMenu.Items.Add(new ToolStripSeparator());

            if (this.profiles.Count == 0)
            {
                ToolStripItem empty = this.trayMenu.Items.Add("（暂无方案）");
                empty.Enabled = false;
            }
            else
            {
                foreach (Profile p in this.profiles)
                {
                    ToolStripItem item = this.trayMenu.Items.Add(p.Name + "  ·  " + p.Summary);
                    Profile captured = p.Clone();
                    item.Click += delegate(object sender, EventArgs e)
                    {
                        ApplyProfile(captured, true);
                    };
                }
            }

            int idx = this.cmbAdapter.SelectedIndex;
            if (idx >= 0 && idx < this.adapters.Count)
            {
                this.trayMenu.Items.Add(new ToolStripSeparator());
                string action = this.currentAdminEnabled == false ? "启用网卡：" : "禁用网卡：";
                ToolStripItem toggle = this.trayMenu.Items.Add(action + this.adapters[idx].Name);
                toggle.Click += delegate(object sender, EventArgs e)
                {
                    ToggleCurrentAdapter(null);
                };
            }

            this.trayMenu.Items.Add(new ToolStripSeparator());
            ToolStripItem exit = this.trayMenu.Items.Add("退出");
            exit.Click += new EventHandler(exit_Click);
        }

        private void RefreshAdapters()
        {
            string selectedId = this.cmbAdapter.SelectedIndex >= 0 &&
                                this.cmbAdapter.SelectedIndex < this.adapters.Count
                ? this.adapters[this.cmbAdapter.SelectedIndex].Id : null;

            this.adapters.Clear();
            this.adapters.AddRange(NetworkManager.GetAdapters());
            this.cmbAdapter.Items.Clear();
            foreach (AdapterInfo a in this.adapters) this.cmbAdapter.Items.Add(a);

            if (this.adapters.Count == 0)
            {
                this.lblCurrent.Text = "未检测到网卡。";
                this.btnToggleAdapter.Enabled = false;
                this.currentAdminEnabled = null;
                return;
            }

            int idx = 0;
            if (selectedId != null)
            {
                for (int i = 0; i < this.adapters.Count; i++)
                {
                    if (string.Equals(this.adapters[i].Id, selectedId, StringComparison.OrdinalIgnoreCase))
                    {
                        idx = i;
                        break;
                    }
                }
            }
            this.cmbAdapter.SelectedIndex = idx;
            UpdateCurrentLabel();
        }

        private void UpdateCurrentLabel()
        {
            int idx = this.cmbAdapter.SelectedIndex;
            if (idx < 0 || idx >= this.adapters.Count)
            {
                this.btnToggleAdapter.Enabled = false;
                return;
            }
            AdapterInfo a = this.adapters[idx];
            this.currentAdminEnabled = NetworkManager.GetAdminState(a.Id);
            string adminText = this.currentAdminEnabled.HasValue
                ? (this.currentAdminEnabled.Value ? "已启用" : "已禁用") : "状态未知";
            this.lblCurrent.Text = string.Format("{0} | {1} | 网关 {2}",
                a.Ip ?? "无 IPv4", adminText, a.Gateway ?? "-");
            this.btnToggleAdapter.Text = this.currentAdminEnabled == false ? "启用网卡" : "禁用网卡";
            this.btnToggleAdapter.Enabled = true;
        }

        private void ToggleCurrentAdapter(bool? forceEnable)
        {
            int idx = this.cmbAdapter.SelectedIndex;
            if (idx < 0 || idx >= this.adapters.Count)
            {
                SetStatus("请先选择目标网卡。", true);
                return;
            }
            AdapterInfo a = this.adapters[idx];
            bool enable = forceEnable.HasValue ? forceEnable.Value : (this.currentAdminEnabled == false);

            string error = NetworkManager.SetAdapterAdminState(a.Id, enable);
            if (error != null)
            {
                SetStatus("网卡操作失败：" + error, true);
                return;
            }
            SetStatus((enable ? "已启用网卡「" : "已禁用网卡「") + a.Name + "」。", false);
            this.trayIcon.ShowBalloonTip(2000, "IP 切换器",
                (enable ? "已启用网卡：" : "已禁用网卡：") + a.Name, ToolTipIcon.Info);
            RefreshAdapters();
            RebuildTrayMenu();
        }

        private void RefreshProfileList()
        {
            this.lstProfiles.Items.Clear();
            foreach (Profile p in this.profiles)
                this.lstProfiles.Items.Add(p.Name + "   |   " + p.Summary + "   |   " + (p.AdapterName ?? ""));
            RebuildTrayMenu();
        }

        private void SelectProfile(Profile p)
        {
            this.txtName.Text = p.Name ?? "";
            this.chkDhcp.Checked = p.Dhcp;
            this.txtIp.Text = p.IpAddress ?? "";
            this.txtMask.Text = p.SubnetMask ?? "255.255.255.0";
            this.txtGateway.Text = p.Gateway ?? "";
            this.txtDns1.Text = p.Dns1 ?? "";
            this.txtDns2.Text = p.Dns2 ?? "";

            for (int i = 0; i < this.adapters.Count; i++)
            {
                if (string.Equals(this.adapters[i].Id, p.AdapterId, StringComparison.OrdinalIgnoreCase))
                {
                    this.cmbAdapter.SelectedIndex = i;
                    return;
                }
            }
            SetStatus("提示：方案「" + p.Name + "」绑定的网卡当前不可用，请重新选择网卡。", false);
        }

        private Profile ReadForm()
        {
            Profile p = new Profile();
            p.Name = this.txtName.Text.Trim();
            p.Dhcp = this.chkDhcp.Checked;
            p.IpAddress = p.Dhcp ? "" : this.txtIp.Text.Trim();
            p.SubnetMask = p.Dhcp ? "" : this.txtMask.Text.Trim();
            p.Gateway = p.Dhcp ? "" : this.txtGateway.Text.Trim();
            p.Dns1 = p.Dhcp ? "" : this.txtDns1.Text.Trim();
            p.Dns2 = p.Dhcp ? "" : this.txtDns2.Text.Trim();

            int idx = this.cmbAdapter.SelectedIndex;
            if (idx >= 0 && idx < this.adapters.Count)
            {
                p.AdapterId = this.adapters[idx].Id;
                p.AdapterName = this.adapters[idx].Name;
            }
            return p;
        }

        private void SetStatus(string text, bool isError)
        {
            this.lblStatus.Text = text;
            this.lblStatus.ForeColor = isError ? Color.Firebrick : Color.SeaGreen;
        }

        private void ApplyProfile(Profile p, bool fromTray)
        {
            string error = NetworkManager.Apply(p);
            if (error != null)
            {
                SetStatus("切换失败：" + error, true);
                if (fromTray) MessageBox.Show(error, "切换失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            SetStatus("已应用方案「" + p.Name + "」→ " + p.AdapterName + "：" + p.Summary, false);
            if (fromTray) this.trayIcon.ShowBalloonTip(2000, "IP 切换器", "已切换至「" + p.Name + "」", ToolTipIcon.Info);
            RefreshAdapters();
        }

        private int FindProfileIndex(string name)
        {
            for (int i = 0; i < this.profiles.Count; i++)
            {
                if (string.Equals(this.profiles[i].Name, name, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        private void SaveProfile(bool forceNew)
        {
            Profile p = ReadForm();
            string error = NetworkManager.Validate(p);
            if (error != null)
            {
                SetStatus("无法保存：" + error, true);
                return;
            }

            int idx = forceNew ? -1 : FindProfileIndex(p.Name);
            if (idx >= 0) this.profiles[idx] = p;
            else this.profiles.Add(p);

            ProfileStore.Save(this.profiles);
            RefreshProfileList();
            for (int i = 0; i < this.lstProfiles.Items.Count; i++)
            {
                if (this.lstProfiles.Items[i].ToString().StartsWith(p.Name + "   |")) this.lstProfiles.SelectedIndex = i;
            }
            SetStatus("已保存方案「" + p.Name + "」。", false);
        }

        private void btnApply_Click(object sender, EventArgs e)
        {
            ApplyProfile(ReadForm(), false);
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            SaveProfile(false);
        }

        private void btnSaveAs_Click(object sender, EventArgs e)
        {
            string name = InputBox.Show("输入新方案名称：", "另存为", this.txtName.Text.Trim(), this);
            if (string.IsNullOrEmpty(name)) return;
            this.txtName.Text = name;
            if (FindProfileIndex(name) >= 0)
            {
                SetStatus("已存在同名方案「" + name + "」，请换一个名称。", true);
                return;
            }
            SaveProfile(true);
        }

        private void btnDelete_Click(object sender, EventArgs e)
        {
            string name = this.txtName.Text.Trim();
            int idx = FindProfileIndex(name);
            if (idx < 0)
            {
                SetStatus("没有名为「" + name + "」的方案可删除。", true);
                return;
            }
            if (MessageBox.Show("确定删除方案「" + name + "」？", "确认删除",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            this.profiles.RemoveAt(idx);
            ProfileStore.Save(this.profiles);
            this.txtName.Clear();
            RefreshProfileList();
            SetStatus("已删除方案「" + name + "」。", false);
        }

        private void btnRefresh_Click(object sender, EventArgs e)
        {
            RefreshAdapters();
            RebuildTrayMenu();
            SetStatus("已刷新网卡状态。", false);
        }

        private void btnToggleAdapter_Click(object sender, EventArgs e)
        {
            ToggleCurrentAdapter(null);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.D))
            {
                ToggleCurrentAdapter(null);
                return true;
            }
            if (keyData == (Keys.Control | Keys.E))
            {
                ToggleCurrentAdapter(true);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void chkDhcp_CheckedChanged(object sender, EventArgs e)
        {
            bool enabled = !this.chkDhcp.Checked;
            this.txtIp.Enabled = enabled;
            this.txtMask.Enabled = enabled;
            this.txtGateway.Enabled = enabled;
            this.txtDns1.Enabled = enabled;
            this.txtDns2.Enabled = enabled;
        }

        private void cmbAdapter_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateCurrentLabel();
        }

        private void lstProfiles_SelectedIndexChanged(object sender, EventArgs e)
        {
            int idx = this.lstProfiles.SelectedIndex;
            if (idx >= 0 && idx < this.profiles.Count) SelectProfile(this.profiles[idx]);
        }

        private void lstProfiles_DoubleClick(object sender, EventArgs e)
        {
            int idx = this.lstProfiles.SelectedIndex;
            if (idx >= 0 && idx < this.profiles.Count) ApplyProfile(this.profiles[idx].Clone(), false);
        }

        private void trayIcon_DoubleClick(object sender, EventArgs e)
        {
            ShowMain();
        }

        private void show_Click(object sender, EventArgs e)
        {
            ShowMain();
        }

        private void exit_Click(object sender, EventArgs e)
        {
            this.allowExit = true;
            this.trayIcon.Visible = false;
            Application.Exit();
        }

        private void ShowMain()
        {
            this.Show();
            this.WindowState = FormWindowState.Normal;
            this.BringToFront();
            this.Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!this.allowExit && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                this.Hide();
                return;
            }
            if (this.trayIcon != null) this.trayIcon.Visible = false;
            base.OnFormClosing(e);
        }

        private sealed class InputBox
        {
            public static string Show(string prompt, string title, string defaultValue, IWin32Window owner)
            {
                Form form = new Form();
                form.Text = title;
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.StartPosition = FormStartPosition.CenterParent;
                form.ClientSize = new Size(320, 110);
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.Font = new Font("Microsoft YaHei UI", 9F);

                Label lbl = new Label();
                lbl.Text = prompt;
                lbl.Location = new Point(14, 14);
                lbl.Size = new Size(292, 22);
                form.Controls.Add(lbl);

                TextBox tb = new TextBox();
                tb.Location = new Point(14, 42);
                tb.Size = new Size(292, 23);
                tb.Text = defaultValue ?? "";
                form.Controls.Add(tb);

                Button ok = new Button();
                ok.Text = "确定";
                ok.DialogResult = DialogResult.OK;
                ok.Location = new Point(152, 76);
                ok.Size = new Size(72, 26);
                form.Controls.Add(ok);

                Button cancel = new Button();
                cancel.Text = "取消";
                cancel.DialogResult = DialogResult.Cancel;
                cancel.Location = new Point(234, 76);
                cancel.Size = new Size(72, 26);
                form.Controls.Add(cancel);

                form.AcceptButton = ok;
                form.CancelButton = cancel;
                return form.ShowDialog(owner) == DialogResult.OK ? tb.Text.Trim() : null;
            }
        }
    }
}
