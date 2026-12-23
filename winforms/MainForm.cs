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
        private Button btnDisable;
        private Button btnEnable;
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
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.MaximizeBox = false;
            this.MinimizeBox = true;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.ClientSize = new Size(520, 700);
            this.MinimumSize = new Size(460, 640);
            this.AutoScaleMode = AutoScaleMode.Dpi;
            this.Font = SystemFonts.MessageBoxFont;

            BuildUi();
            BuildTray();
            RefreshAdapters();
            RefreshProfileList();
            if (this.profiles.Count > 0) SelectProfile(this.profiles[0]);
            SetStatus("就绪。双击方案一键切换；Ctrl+D 禁用网卡，Ctrl+E 启用网卡。", false);
        }

        private static Label MakeLabel(string text)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.AutoSize = true;
            lbl.Margin = new Padding(0, 3, 0, 3);
            return lbl;
        }

        private static Button MakeButton(string text)
        {
            Button b = new Button();
            b.Text = text;
            b.AutoSize = true;
            b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.MinimumSize = new Size(72, 28);
            b.Margin = new Padding(0, 2, 8, 2);
            b.UseVisualStyleBackColor = true;
            return b;
        }

        private static void AddFieldRow(TableLayoutPanel panel, ref int row, string caption, out TextBox box)
        {
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            Label lbl = MakeLabel(caption);
            panel.Controls.Add(lbl, 0, row);

            TextBox tb = new TextBox();
            tb.Dock = DockStyle.Fill;
            tb.Margin = new Padding(4, 2, 0, 2);
            panel.Controls.Add(tb, 1, row);
            box = tb;
            row++;
        }

        private void BuildUi()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.RowCount = 4;
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 105F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 330F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58F));
            root.Padding = new Padding(10, 8, 10, 8);
            this.Controls.Add(root);

            // Row 0: 网卡选择与管理
            TableLayoutPanel top = new TableLayoutPanel();
            top.Dock = DockStyle.Fill;
            top.ColumnCount = 3;
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            top.RowCount = 3;
            top.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
            top.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
            top.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            top.Margin = new Padding(0, 0, 0, 8);
            root.Controls.Add(top, 0, 0);

            top.Controls.Add(MakeLabel("目标网卡："), 0, 0);

            this.cmbAdapter = new ComboBox();
            this.cmbAdapter.DropDownStyle = ComboBoxStyle.DropDownList;
            this.cmbAdapter.Dock = DockStyle.Fill;
            this.cmbAdapter.Margin = new Padding(4, 0, 6, 0);
            this.cmbAdapter.SelectedIndexChanged += new EventHandler(cmbAdapter_SelectedIndexChanged);
            top.Controls.Add(this.cmbAdapter, 1, 0);

            this.btnRefresh = MakeButton("刷新");
            top.Controls.Add(this.btnRefresh, 2, 0);

            this.lblCurrent = new Label();
            this.lblCurrent.Dock = DockStyle.Fill;
            this.lblCurrent.AutoSize = false;
            this.lblCurrent.AutoEllipsis = true;
            this.lblCurrent.ForeColor = Color.Gray;
            this.lblCurrent.Margin = new Padding(0, 4, 0, 2);
            top.Controls.Add(this.lblCurrent, 0, 1);
            top.SetColumnSpan(this.lblCurrent, 3);

            FlowLayoutPanel adminBtns = new FlowLayoutPanel();
            adminBtns.Dock = DockStyle.Fill;
            adminBtns.AutoSize = true;
            adminBtns.WrapContents = true;
            adminBtns.Margin = new Padding(0, 2, 0, 0);
            this.btnDisable = MakeButton("禁用网卡");
            this.btnEnable = MakeButton("启用网卡");
            this.btnDisable.Click += new EventHandler(btnDisable_Click);
            this.btnEnable.Click += new EventHandler(btnEnable_Click);
            adminBtns.Controls.Add(this.btnDisable);
            adminBtns.Controls.Add(this.btnEnable);
            top.Controls.Add(adminBtns, 0, 2);
            top.SetColumnSpan(adminBtns, 3);

            // Row 1: 方案配置
            GroupBox grp = new GroupBox();
            grp.Text = "方案配置";
            grp.Dock = DockStyle.Fill;
            grp.Padding = new Padding(8, 4, 8, 6);
            grp.Margin = new Padding(0, 0, 0, 8);
            root.Controls.Add(grp, 0, 1);

            TableLayoutPanel form = new TableLayoutPanel();
            form.Dock = DockStyle.Fill;
            form.ColumnCount = 2;
            form.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            grp.Controls.Add(form);

            int row = 0;
            AddFieldRow(form, ref row, "方案名称：", out this.txtName);

            form.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            this.chkDhcp = new CheckBox();
            this.chkDhcp.Text = "自动获取 IP 地址和 DNS（DHCP）";
            this.chkDhcp.AutoSize = true;
            this.chkDhcp.Margin = new Padding(2, 4, 0, 6);
            this.chkDhcp.CheckedChanged += new EventHandler(chkDhcp_CheckedChanged);
            form.Controls.Add(this.chkDhcp, 0, row);
            form.SetColumnSpan(this.chkDhcp, 2);
            row++;

            AddFieldRow(form, ref row, "IPv4 地址：", out this.txtIp);
            AddFieldRow(form, ref row, "子网掩码：", out this.txtMask);
            AddFieldRow(form, ref row, "默认网关：", out this.txtGateway);
            AddFieldRow(form, ref row, "首选 DNS：", out this.txtDns1);
            AddFieldRow(form, ref row, "备用 DNS：", out this.txtDns2);
            this.txtMask.Text = "255.255.255.0";

            form.RowStyles.Add(new RowStyle(SizeType.Absolute, 40F));
            FlowLayoutPanel actions = new FlowLayoutPanel();
            actions.Dock = DockStyle.Fill;
            actions.AutoSize = true;
            actions.WrapContents = true;
            actions.Margin = new Padding(0, 8, 0, 0);
            Button btnApply = MakeButton("一键应用");
            Button btnSave = MakeButton("保存方案");
            Button btnSaveAs = MakeButton("另存为");
            Button btnDelete = MakeButton("删除");
            btnApply.Click += new EventHandler(btnApply_Click);
            btnSave.Click += new EventHandler(btnSave_Click);
            btnSaveAs.Click += new EventHandler(btnSaveAs_Click);
            btnDelete.Click += new EventHandler(btnDelete_Click);
            actions.Controls.Add(btnApply);
            actions.Controls.Add(btnSave);
            actions.Controls.Add(btnSaveAs);
            actions.Controls.Add(btnDelete);
            form.Controls.Add(actions, 0, row);
            form.SetColumnSpan(actions, 2);

            // Row 2: 已保存方案列表
            GroupBox grpList = new GroupBox();
            grpList.Text = "已保存方案（双击即可切换）";
            grpList.Dock = DockStyle.Fill;
            grpList.Padding = new Padding(6, 6, 6, 6);
            grpList.Margin = new Padding(0, 0, 0, 8);
            root.Controls.Add(grpList, 0, 2);

            this.lstProfiles = new ListBox();
            this.lstProfiles.Dock = DockStyle.Fill;
            this.lstProfiles.IntegralHeight = false;
            this.lstProfiles.SelectedIndexChanged += new EventHandler(lstProfiles_SelectedIndexChanged);
            this.lstProfiles.DoubleClick += new EventHandler(lstProfiles_DoubleClick);
            grpList.Controls.Add(this.lstProfiles);

            // Row 3: 状态与配置路径
            TableLayoutPanel footer = new TableLayoutPanel();
            footer.Dock = DockStyle.Fill;
            footer.AutoSize = true;
            footer.ColumnCount = 1;
            footer.RowCount = 2;
            footer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            footer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.Controls.Add(footer, 0, 3);

            this.lblStatus = new Label();
            this.lblStatus.Dock = DockStyle.Fill;
            this.lblStatus.AutoSize = false;
            this.lblStatus.MinimumSize = new Size(0, 34);
            this.lblStatus.ForeColor = Color.SeaGreen;
            footer.Controls.Add(this.lblStatus, 0, 0);

            Label tip = new Label();
            tip.Text = "配置文件：" + ProfileStore.Location;
            tip.AutoSize = true;
            tip.AutoEllipsis = true;
            tip.ForeColor = Color.Silver;
            footer.Controls.Add(tip, 0, 1);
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
                string adapterName = this.adapters[idx].Name;
                this.trayMenu.Items.Add(new ToolStripSeparator());

                ToolStripItem disable = this.trayMenu.Items.Add("禁用网卡：" + adapterName);
                disable.Click += delegate(object sender, EventArgs e) { ToggleAdapter(false, true); };

                ToolStripItem enable = this.trayMenu.Items.Add("启用网卡：" + adapterName);
                enable.Click += delegate(object sender, EventArgs e) { ToggleAdapter(true, true); };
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
            this.cmbAdapter.SelectedIndexChanged -= new EventHandler(cmbAdapter_SelectedIndexChanged);
            try
            {
                this.cmbAdapter.Items.Clear();
                foreach (AdapterInfo a in this.adapters) this.cmbAdapter.Items.Add(a);
            }
            finally
            {
                this.cmbAdapter.SelectedIndexChanged += new EventHandler(cmbAdapter_SelectedIndexChanged);
            }

            if (this.adapters.Count == 0)
            {
                this.lblCurrent.Text = "未检测到网卡。";
                this.btnDisable.Enabled = false;
                this.btnEnable.Enabled = false;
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
            this.btnDisable.Enabled = true;
            this.btnEnable.Enabled = true;
            UpdateCurrentLabel();
        }

        private void UpdateCurrentLabel()
        {
            int idx = this.cmbAdapter.SelectedIndex;
            if (idx < 0 || idx >= this.adapters.Count) return;
            AdapterInfo a = this.adapters[idx];
            this.currentAdminEnabled = NetworkManager.GetAdminState(a.Id);
            string adminText = this.currentAdminEnabled.HasValue
                ? (this.currentAdminEnabled.Value ? "管理状态：已启用" : "管理状态：已禁用")
                : "管理状态：未知";
            this.lblCurrent.Text = string.Format("{0} | {1} | 网关 {2}",
                a.Ip ?? "无 IPv4", adminText, a.Gateway ?? "-");
        }

        private void RefreshProfileList()
        {
            int selected = this.lstProfiles.SelectedIndex;
            this.lstProfiles.Items.Clear();
            foreach (Profile p in this.profiles)
                this.lstProfiles.Items.Add(p.Name + "   |   " + p.Summary + "   |   " + (p.AdapterName ?? ""));
            if (selected >= 0 && selected < this.lstProfiles.Items.Count)
                this.lstProfiles.SelectedIndex = selected;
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
            bool updated = idx >= 0;
            if (updated) this.profiles[idx] = p;
            else this.profiles.Add(p);

            ProfileStore.Save(this.profiles);
            RefreshProfileList();
            for (int i = 0; i < this.lstProfiles.Items.Count; i++)
            {
                if (this.lstProfiles.Items[i].ToString().StartsWith(p.Name + "   |"))
                {
                    this.lstProfiles.SelectedIndex = i;
                    break;
                }
            }
            SetStatus((updated ? "已更新方案「" : "已保存方案「") + p.Name + "」。", false);
        }

        private void ToggleAdapter(bool enable, bool fromTray)
        {
            int idx = this.cmbAdapter.SelectedIndex;
            if (idx < 0 || idx >= this.adapters.Count)
            {
                SetStatus("请先选择目标网卡。", true);
                return;
            }
            AdapterInfo a = this.adapters[idx];
            string error = NetworkManager.SetAdapterAdminState(a.Id, enable);
            if (error != null)
            {
                SetStatus("网卡操作失败：" + error, true);
                if (fromTray) MessageBox.Show(error, "网卡操作失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            SetStatus((enable ? "已启用网卡「" : "已禁用网卡「") + a.Name + "」。", false);
            this.trayIcon.ShowBalloonTip(2000, "IP 切换器",
                (enable ? "已启用网卡：" : "已禁用网卡：") + a.Name, ToolTipIcon.Info);
            RefreshAdapters();
            RebuildTrayMenu();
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

        private void btnDisable_Click(object sender, EventArgs e)
        {
            ToggleAdapter(false, false);
        }

        private void btnEnable_Click(object sender, EventArgs e)
        {
            ToggleAdapter(true, false);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.D))
            {
                ToggleAdapter(false, false);
                return true;
            }
            if (keyData == (Keys.Control | Keys.E))
            {
                ToggleAdapter(true, false);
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
            RebuildTrayMenu();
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
            RestoreFromTray();
        }

        private void show_Click(object sender, EventArgs e)
        {
            RestoreFromTray();
        }

        private void exit_Click(object sender, EventArgs e)
        {
            this.allowExit = true;
            this.trayIcon.Visible = false;
            Application.Exit();
        }

        public void RestoreFromTray()
        {
            if (this.InvokeRequired)
            {
                this.BeginInvoke(new MethodInvoker(RestoreFromTray));
                return;
            }
            this.Show();
            this.WindowState = FormWindowState.Normal;
            this.BringToFront();
            this.Activate();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0400 + 100)
            {
                RestoreFromTray();
                return;
            }
            base.WndProc(ref m);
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
                form.AutoSize = true;
                form.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                form.MinimumSize = new Size(340, 130);
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.Font = SystemFonts.MessageBoxFont;

                TableLayoutPanel panel = new TableLayoutPanel();
                panel.Dock = DockStyle.Fill;
                panel.AutoSize = true;
                panel.ColumnCount = 1;
                panel.RowCount = 3;
                panel.Padding = new Padding(12);
                form.Controls.Add(panel);

                Label lbl = new Label();
                lbl.Text = prompt;
                lbl.AutoSize = true;
                panel.Controls.Add(lbl, 0, 0);

                TextBox tb = new TextBox();
                tb.Dock = DockStyle.Fill;
                tb.Text = defaultValue ?? "";
                tb.Margin = new Padding(0, 6, 0, 10);
                panel.Controls.Add(tb, 0, 1);

                FlowLayoutPanel btns = new FlowLayoutPanel();
                btns.Dock = DockStyle.Fill;
                btns.AutoSize = true;
                btns.FlowDirection = FlowDirection.RightToLeft;
                Button ok = MakeButton("确定");
                Button cancel = MakeButton("取消");
                ok.DialogResult = DialogResult.OK;
                cancel.DialogResult = DialogResult.Cancel;
                btns.Controls.Add(ok);
                btns.Controls.Add(cancel);
                panel.Controls.Add(btns, 0, 2);

                form.AcceptButton = ok;
                form.CancelButton = cancel;
                return form.ShowDialog(owner) == DialogResult.OK ? tb.Text.Trim() : null;
            }
        }
    }
}
