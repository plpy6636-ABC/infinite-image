using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace InfiniteImage
{
    public class GenRequest
    {
        public string Prompt;
        public string Style;
        public string Token;
        public int Width;
        public int Height;
        public int Count;
    }

    public class GenResult
    {
        public byte[] Data;
        public string Path;
        public double Seconds;
    }

    public class MainForm : Form
    {
        const string UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0 Safari/537.36";

        [ThreadStatic] static double cooldownAccum;

        TextBox txtPrompt;
        TextBox txtToken;
        ComboBox cboStyle;
        ComboBox cboSize;
        NumericUpDown numW, numH, numCount;
        Button btnGenerate, btnSaveAs, btnOpenFolder;
        Label lblStatus, lblEstimate, lblHint;
        PictureBox pic;
        ProgressBar progress;
        System.Windows.Forms.Timer uiTimer;
        BackgroundWorker bw;

        bool busy;
        byte[] lastBytes;
        DateTime genStart;
        int estTotal;
        int curIndex, curCount;
        volatile string coolMsg;
        readonly List<double> perImage = new List<double>();
        string autoPrompt;
        int autoStyle = -1;

        public MainForm()
        {
            InitUi();
        }

        internal void SetAutoPrompt(string p)
        {
            autoPrompt = p;
        }

        internal void SetAutoStyle(int idx)
        {
            autoStyle = idx;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (!string.IsNullOrEmpty(autoPrompt))
            {
                if (autoStyle >= 0 && autoStyle < cboStyle.Items.Count)
                    cboStyle.SelectedIndex = autoStyle;
                txtPrompt.Text = autoPrompt;
                UpdateEstimate();
                StartGenerate();
            }
        }

        string OutDir
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "无限作图");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
        }

        // ================= UI =================
        void InitUi()
        {
            Text = "无限作图 · AI 图片生成器（免费无限）";
            ClientSize = new Size(980, 780);
            MinimumSize = new Size(880, 620);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.White;
            Font = new Font("Microsoft YaHei UI", 9F);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { Icon = SystemIcons.Application; }

            // ---------- 顶部区域 ----------
            TableLayoutPanel top = new TableLayoutPanel();
            top.Dock = DockStyle.Top;
            top.AutoSize = true;
            top.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            top.ColumnCount = 1;
            top.RowCount = 4;
            top.Padding = new Padding(14, 10, 14, 10);
            top.BackColor = Color.FromArgb(249, 250, 252);
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            top.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            top.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            top.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            top.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            Label lblPrompt = new Label();
            lblPrompt.Text = "提示词（中文 / 英文均可，写得越具体效果越好）";
            lblPrompt.AutoSize = true;
            lblPrompt.ForeColor = Color.FromArgb(90, 98, 110);
            lblPrompt.Margin = new Padding(0, 0, 0, 4);

            txtPrompt = new TextBox();
            txtPrompt.Multiline = true;
            txtPrompt.ScrollBars = ScrollBars.Vertical;
            txtPrompt.Font = new Font("Microsoft YaHei UI", 10.5F);
            txtPrompt.Dock = DockStyle.Fill;
            txtPrompt.Height = 66;
            txtPrompt.Margin = new Padding(0, 0, 0, 8);
            txtPrompt.KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.Control && e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    StartGenerate();
                }
            };

            FlowLayoutPanel row1 = new FlowLayoutPanel();
            row1.AutoSize = true;
            row1.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            row1.WrapContents = false;
            row1.FlowDirection = FlowDirection.LeftToRight;
            row1.Margin = new Padding(0, 0, 0, 8);

            Label lblStyle = MakeLabel("风格");
            cboStyle = new ComboBox();
            cboStyle.DropDownStyle = ComboBoxStyle.DropDownList;
            cboStyle.Width = 120;
            cboStyle.Items.AddRange(new object[] {
                "默认（通用）", "赛博朋克", "写实摄影", "动漫二次元", "数字艺术",
                "3D 渲染", "像素风", "油画", "水彩", "素描" });
            cboStyle.SelectedIndex = 0;
            cboStyle.Margin = new Padding(6, 0, 10, 0);

            Label lblSize = MakeLabel("尺寸");
            cboSize = new ComboBox();
            cboSize.DropDownStyle = ComboBoxStyle.DropDownList;
            cboSize.Width = 132;
            cboSize.Items.AddRange(new object[] {
                "1024×1024 方形", "1536×1024 横版", "1024×1536 竖版",
                "1536×2048 海报", "1280×720 宽屏", "768×1024 方竖" });
            cboSize.SelectedIndex = 0;
            cboSize.Margin = new Padding(6, 0, 10, 0);
            cboSize.SelectedIndexChanged += delegate (object s, EventArgs e)
            {
                int[,] table = new int[,] {
                    {1024,1024},{1536,1024},{1024,1536},{1536,2048},{1280,720},{768,1024} };
                int i = cboSize.SelectedIndex;
                if (i >= 0 && i < 6)
                {
                    numW.Value = ClampIn(table[i, 0], numW);
                    numH.Value = ClampIn(table[i, 1], numH);
                }
                UpdateEstimate();
            };

            Label lblW = MakeLabel("宽");
            numW = MakeNum(1024, 256, 2048);
            numW.ValueChanged += delegate (object s, EventArgs e) { UpdateEstimate(); };

            Label lblH = MakeLabel("高");
            numH = MakeNum(1024, 256, 2048);
            numH.ValueChanged += delegate (object s, EventArgs e) { UpdateEstimate(); };

            Label lblN = MakeLabel("数量");
            numCount = MakeNum(1, 1, 4);
            numCount.ValueChanged += delegate (object s, EventArgs e) { UpdateEstimate(); };

            btnGenerate = new Button();
            btnGenerate.Text = "开始生成";
            btnGenerate.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            btnGenerate.BackColor = Color.FromArgb(64, 110, 245);
            btnGenerate.ForeColor = Color.White;
            btnGenerate.FlatStyle = FlatStyle.Flat;
            btnGenerate.FlatAppearance.BorderSize = 0;
            btnGenerate.Size = new Size(122, 32);
            btnGenerate.Margin = new Padding(12, 0, 0, 0);
            btnGenerate.Cursor = Cursors.Hand;
            btnGenerate.Click += delegate (object s, EventArgs e) { StartGenerate(); };

            lblEstimate = new Label();
            lblEstimate.AutoSize = true;
            lblEstimate.ForeColor = Color.FromArgb(64, 110, 245);
            lblEstimate.Text = "预计 约 0 秒";
            lblEstimate.Margin = new Padding(0, 7, 14, 0);

            row1.Controls.Add(lblStyle);
            row1.Controls.Add(cboStyle);
            row1.Controls.Add(lblSize);
            row1.Controls.Add(cboSize);
            row1.Controls.Add(lblW);
            row1.Controls.Add(numW);
            row1.Controls.Add(lblH);
            row1.Controls.Add(numH);
            row1.Controls.Add(lblN);
            row1.Controls.Add(numCount);
            row1.Controls.Add(btnGenerate);

            FlowLayoutPanel row2 = new FlowLayoutPanel();
            row2.AutoSize = true;
            row2.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            row2.WrapContents = false;
            row2.FlowDirection = FlowDirection.LeftToRight;
            row2.Margin = new Padding(0);

            Label lblToken = MakeLabel("Token（可选）");
            txtToken = new TextBox();
            txtToken.Width = 230;
            txtToken.Font = new Font("Consolas", 9F);
            txtToken.Margin = new Padding(6, 0, 12, 0);
            txtToken.TextChanged += delegate (object s, EventArgs e) { UpdateEstimate(); };

            lblHint = new Label();
            lblHint.AutoSize = true;
            lblHint.ForeColor = Color.FromArgb(140, 146, 156);
            lblHint.Text = "免费版每 45 秒 1 张（自动排队）；填 Token 可解除限速并去水印";
            lblHint.Margin = new Padding(0, 4, 0, 0);

            row2.Controls.Add(lblToken);
            row2.Controls.Add(txtToken);
            row2.Controls.Add(lblHint);

            ToolTip tip = new ToolTip();
            tip.SetToolTip(txtToken,
                "免费 Token 领取：https://enter.pollinations.ai\n注册后复制 API Key 粘到这里，可解除 45 秒限制并去掉水印");
            tip.SetToolTip(lblHint, "领取地址：https://enter.pollinations.ai");
            tip.SetToolTip(lblEstimate, "按图片尺寸 + 数量（+ 免费版 45 秒冷却）估算，实际会有波动");

            top.Controls.Add(lblPrompt, 0, 0);
            top.Controls.Add(txtPrompt, 0, 1);
            top.Controls.Add(row1, 0, 2);
            top.Controls.Add(row2, 0, 3);

            // ---------- 预览区 ----------
            pic = new PictureBox();
            pic.Dock = DockStyle.Fill;
            pic.BackColor = Color.FromArgb(26, 28, 34);
            pic.SizeMode = PictureBoxSizeMode.Zoom;

            // ---------- 底部状态栏 ----------
            Panel statusBar = new Panel();
            statusBar.Dock = DockStyle.Bottom;
            statusBar.Height = 58;
            statusBar.BackColor = Color.FromArgb(249, 250, 252);
            statusBar.Padding = new Padding(14, 10, 14, 10);

            TableLayoutPanel sb = new TableLayoutPanel();
            sb.Dock = DockStyle.Fill;
            sb.ColumnCount = 5;
            sb.RowCount = 1;
            sb.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            sb.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            sb.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            sb.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            sb.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            progress = new ProgressBar();
            progress.Style = ProgressBarStyle.Continuous;
            progress.Maximum = 100;
            progress.Size = new Size(150, 14);
            progress.Margin = new Padding(0, 6, 12, 0);

            lblStatus = new Label();
            lblStatus.Text = "输入提示词后点「开始生成」，图片自动保存到「图片\\无限作图」。";
            lblStatus.ForeColor = Color.FromArgb(90, 98, 110);
            lblStatus.AutoEllipsis = true;
            lblStatus.Dock = DockStyle.Fill;
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;

            btnSaveAs = new Button();
            btnSaveAs.Text = "另存为…";
            btnSaveAs.Size = new Size(96, 30);
            btnSaveAs.Margin = new Padding(8, 0, 0, 0);
            btnSaveAs.Enabled = false;
            btnSaveAs.Click += delegate (object s, EventArgs e) { SaveAs(); };

            btnOpenFolder = new Button();
            btnOpenFolder.Text = "打开文件夹";
            btnOpenFolder.Size = new Size(104, 30);
            btnOpenFolder.Margin = new Padding(8, 0, 0, 0);
            btnOpenFolder.Click += delegate (object s, EventArgs e) { OpenFolder(); };

            sb.Controls.Add(progress, 0, 0);
            sb.Controls.Add(lblStatus, 1, 0);
            sb.Controls.Add(lblEstimate, 2, 0);
            sb.Controls.Add(btnSaveAs, 3, 0);
            sb.Controls.Add(btnOpenFolder, 4, 0);
            statusBar.Controls.Add(sb);

            Controls.Add(pic);
            Controls.Add(statusBar);
            Controls.Add(top);

            // ---------- 后台任务 & 计时器 ----------
            uiTimer = new System.Windows.Forms.Timer();
            uiTimer.Interval = 250;
            uiTimer.Tick += TimerTick;

            SetSink(delegate (string m) { coolMsg = m; });

            bw = new BackgroundWorker();
            bw.DoWork += BwDoWork;
            bw.RunWorkerCompleted += BwDone;

            UpdateEstimate();
            txtPrompt.Focus();
        }

        static Label MakeLabel(string text)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Margin = new Padding(0, 7, 0, 0);
            return l;
        }

        static NumericUpDown MakeNum(int value, int min, int max)
        {
            NumericUpDown n = new NumericUpDown();
            n.Minimum = min;
            n.Maximum = max;
            n.Increment = max <= 8 ? 1 : 64;
            n.Value = Math.Max(min, Math.Min(max, value));
            n.Width = 68;
            n.Margin = new Padding(6, 0, 10, 0);
            return n;
        }

        static decimal ClampIn(int v, NumericUpDown n)
        {
            if (v < n.Minimum) return n.Minimum;
            if (v > n.Maximum) return n.Maximum;
            return v;
        }

        // ================= 时长预估 =================
        double PerImageSeconds()
        {
            double area = (double)numW.Value * (double)numH.Value;
            double est = 5.0 + area / 160000.0;
            if (est < 6) est = 6;
            if (est > 40) est = 40;

            if (perImage.Count > 0)
            {
                double sum = 0;
                foreach (double t in perImage) sum += t;
                double avg = sum / perImage.Count;
                est = (est + avg) / 2.0;
            }
            return est;
        }

        int EstimateTotalSeconds()
        {
            int n = (int)numCount.Value;
            double total = PerImageSeconds() * n;
            bool hasToken = txtToken.Text.Trim().Length > 0;
            if (!hasToken && n > 1) total += 45 * (n - 1);
            return (int)Math.Max(3, Math.Round(total));
        }

        void UpdateEstimate()
        {
            if (busy || lblEstimate == null) return;
            lblEstimate.Text = string.Format("预计 约 {0} 秒", EstimateTotalSeconds());
        }

        // ================= 生成流程 =================
        string StyleParam()
        {
            switch (cboStyle.SelectedIndex)
            {
                case 1: return "cyberpunk";
                case 2: return "photo";
                case 3: return "anime";
                case 4: return "digital-art";
                case 5: return "3d";
                case 6: return "pixel-art";
                case 7: return "painting";
                case 8: return "watercolor";
                case 9: return "sketch";
                default: return "";
            }
        }

        void StartGenerate()
        {
            if (busy) return;
            string p = txtPrompt.Text.Trim();
            if (p.Length == 0)
            {
                MessageBox.Show(this, "请先输入提示词，比如：赛博朋克城市夜景，霓虹灯，雨天。", "提示",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                txtPrompt.Focus();
                return;
            }

            GenRequest req = new GenRequest();
            req.Prompt = p;
            req.Style = StyleParam();
            req.Width = (int)numW.Value;
            req.Height = (int)numH.Value;
            req.Count = (int)numCount.Value;
            req.Token = txtToken.Text.Trim();

            busy = true;
            coolMsg = null;
            curIndex = 1;
            curCount = req.Count;
            estTotal = EstimateTotalSeconds();
            genStart = DateTime.Now;

            btnGenerate.Enabled = false;
            btnGenerate.Text = "生成中…";
            btnGenerate.BackColor = Color.FromArgb(150, 165, 200);
            btnSaveAs.Enabled = false;
            progress.Maximum = estTotal;
            progress.Value = 0;
            lblStatus.Text = "正在生成…";
            lblEstimate.Text = string.Format("预计 约 {0} 秒", estTotal);

            uiTimer.Start();
            bw.RunWorkerAsync(req);
        }

        void TimerTick(object sender, EventArgs e)
        {
            double used = (DateTime.Now - genStart).TotalSeconds;
            int max = Math.Max(1, estTotal);
            int val = (int)Math.Min(max, Math.Floor(used));
            if (progress.Value != val) progress.Value = val;

            string part = curCount > 1
                ? string.Format("（第 {0}/{1} 张）", curIndex, curCount)
                : "";

            string cm = coolMsg;
            if (cm != null && cm.Length > 0)
            {
                lblStatus.Text = string.Format("⏳ {0}{1}　已用 {2:0} 秒", cm, part, used);
            }
            else
            {
                lblStatus.Text = string.Format("⏳ 正在生成{0}…　已用 {1:0} 秒 / 预计 约 {2} 秒",
                    part, used, max);
            }
        }

        void BwDoWork(object sender, DoWorkEventArgs e)
        {
            GenRequest req = (GenRequest)e.Argument;
            List<GenResult> results = new List<GenResult>();
            string error = null;

            for (int i = 0; i < req.Count; i++)
            {
                if (bw.CancellationPending) break;
                curIndex = i + 1;
                coolMsg = null;

                try
                {
                    DateTime t0 = DateTime.Now;
                    byte[] data = DownloadWithRetry(req, string.Empty);
                    coolMsg = null;
                    double secs = (DateTime.Now - t0).TotalSeconds - cooldownAccum;
                    if (secs < 0.5) secs = 0.5;
                    string path = BuildPath(req.Prompt, i + 1);
                    File.WriteAllBytes(path, data);

                    GenResult r = new GenResult();
                    r.Data = data;
                    r.Path = path;
                    r.Seconds = secs;
                    results.Add(r);
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                    break;
                }
            }

            e.Result = new object[] { results, error };
        }

        void BwDone(object sender, RunWorkerCompletedEventArgs e)
        {
            uiTimer.Stop();
            busy = false;
            btnGenerate.Enabled = true;
            btnGenerate.Text = "开始生成";
            btnGenerate.BackColor = Color.FromArgb(64, 110, 245);
            coolMsg = null;
            progress.Value = 0;

            if (e.Error != null)
            {
                lblStatus.Text = "❌ 生成失败：" + e.Error.Message;
                MessageBox.Show(this, "生成出错：" + e.Error.Message, "错误",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                UpdateEstimate();
                return;
            }

            object[] arr = (object[])e.Result;
            List<GenResult> list = (List<GenResult>)arr[0];
            string err = (string)arr[1];
            double used = (DateTime.Now - genStart).TotalSeconds;

            if (list != null && list.Count > 0)
            {
                foreach (GenResult r in list) perImage.Add(r.Seconds);
                while (perImage.Count > 8) perImage.RemoveAt(0);

                ShowImage(list[0].Data);
                btnSaveAs.Enabled = true;

                if (err == null || err.Length == 0)
                {
                    lblStatus.Text = string.Format("✅ 完成 {0} 张，用时 {1:0} 秒 → 已保存到 {2}",
                        list.Count, used, OutDir);
                }
                else
                {
                    lblStatus.Text = string.Format("✅ 已保存 {0} 张（用时 {1:0} 秒），后面失败：{2}",
                        list.Count, used, err);
                }
            }
            else
            {
                lblStatus.Text = "❌ 生成失败";
                MessageBox.Show(this,
                    "生成失败：" + (err == null ? "未知错误" : err) +
                    "\r\n\r\n小贴士：免费服务偶尔限流或超时，等几秒再点一次即可。",
                    "失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            UpdateEstimate();
        }

        void ShowImage(byte[] data)
        {
            lastBytes = data;
            Image old = pic.Image;
            using (MemoryStream ms = new MemoryStream(data))
            {
                pic.Image = new Bitmap(ms);
            }
            if (old != null) old.Dispose();
        }

        string BuildPath(string prompt, int index)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char c in prompt)
            {
                if (sb.Length >= 24) break;
                if (char.IsLetterOrDigit(c) || c > 127) sb.Append(c);
                else if (c == ' ') sb.Append('_');
            }
            string baseName = sb.ToString().Trim('_');
            if (baseName.Length == 0) baseName = "image";
            foreach (char bad in Path.GetInvalidFileNameChars()) baseName = baseName.Replace(bad, '_');

            string name = string.Format("{0}_{1}_{2}.png", baseName,
                DateTime.Now.ToString("yyyyMMdd_HHmmss"), index);
            return Path.Combine(OutDir, name);
        }

        // ================= 网络 =================
        static byte[] DownloadWithRetry(GenRequest req, string dummy)
        {
            cooldownAccum = 0;
            string lastError = null;
            int rateWaits = 0;

            for (int attempt = 0; attempt < 6; attempt++)
            {
                if (attempt > 0) Thread.Sleep(600 + 500 * attempt);

                try
                {
                    int seed = Math.Abs(Guid.NewGuid().GetHashCode()) % 100000000;
                    string url = BuildUrl(req, seed);
                    byte[] data = Download(url, req.Token);

                    if (data == null || data.Length < 800) throw new Exception("返回内容为空或过小");
                    bool isPng = data.Length > 8 && data[0] == 0x89 && data[1] == 0x50;
                    bool isJpg = data.Length > 3 && data[0] == 0xFF && data[1] == 0xD8;
                    if (!isPng && !isJpg) throw new Exception("服务返回的不是图片（可能被限流）");
                    return data;
                }
                catch (WebException wex)
                {
                    HttpWebResponse hr = wex.Response as HttpWebResponse;
                    int code = hr == null ? 0 : (int)hr.StatusCode;

                    if (code == 402 && rateWaits < 3)
                    {
                        rateWaits++;
                        int wait = ParseRetrySeconds(hr);
                        cooldownAccum += wait;
                        for (int s = wait; s > 0; s--)
                        {
                            if (_sink != null)
                                _sink(string.Format("免费额度冷却：{0} 秒后自动重试", s));
                            Thread.Sleep(1000);
                        }
                        attempt--;
                        continue;
                    }

                    lastError = hr != null
                        ? string.Format("服务器返回 {0}（稍后重试或减少并发）", code)
                        : wex.Message;
                }
                catch (Exception ex)
                {
                    lastError = ex.Message;
                }
            }
            throw new Exception(lastError == null ? "网络错误" : lastError);
        }

        // 供后台线程把"冷却倒计时"文案推给界面
        static Action<string> _sink;
        internal static void SetSink(Action<string> sink) { _sink = sink; }

        static int ParseRetrySeconds(HttpWebResponse hr)
        {
            try
            {
                string body;
                using (Stream s = hr.GetResponseStream())
                using (StreamReader sr = new StreamReader(s, Encoding.UTF8))
                    body = sr.ReadToEnd();

                System.Text.RegularExpressions.Match m =
                    System.Text.RegularExpressions.Regex.Match(body, @"Retry after (\d+)s");
                if (m.Success)
                {
                    int v;
                    if (int.TryParse(m.Groups[1].Value, out v))
                        return Math.Max(3, Math.Min(120, v));
                }
            }
            catch { }

            try
            {
                string h = hr.Headers["Retry-After"];
                int v2;
                if (h != null && int.TryParse(h, out v2)) return Math.Max(3, Math.Min(120, v2));
            }
            catch { }

            return 45;
        }

        static string StyleSuffix(string style)
        {
            switch (style)
            {
                case "cyberpunk": return ", cyberpunk city, neon lights, futuristic, night, rain, wet reflective street, high contrast, cinematic, ultra detailed";
                case "photo": return ", photorealistic, cinematic lighting, 8k, ultra detailed";
                case "anime": return ", anime style, cel shading, vibrant, clean lineart";
                case "digital-art": return ", digital art, highly detailed, concept art";
                case "3d": return ", 3d render, octane render, soft studio light, c4d";
                case "pixel-art": return ", pixel art, 16-bit";
                case "painting": return ", oil painting, thick brush strokes";
                case "watercolor": return ", watercolor painting, soft edges";
                case "sketch": return ", pencil sketch, line drawing";
                default: return "";
            }
        }

        static string BuildUrl(GenRequest req, int seed)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("https://image.pollinations.ai/prompt/");
            sb.Append(Uri.EscapeDataString(req.Prompt + StyleSuffix(req.Style)));
            sb.Append("?width=").Append(req.Width);
            sb.Append("&height=").Append(req.Height);
            sb.Append("&model=flux");
            sb.Append("&nologo=true");
            sb.Append("&private=true");
            sb.Append("&seed=").Append(seed);
            if (req.Style != null && req.Style.Length > 0)
                sb.Append("&style=").Append(req.Style);
            if (req.Token != null && req.Token.Length > 0)
                sb.Append("&token=").Append(Uri.EscapeDataString(req.Token));
            return sb.ToString();
        }

        static byte[] Download(string url, string token)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = UA;
            req.Accept = "image/avif,image/webp,image/png,image/*,*/*;q=0.8";
            req.Timeout = 45000;
            req.ReadWriteTimeout = 180000;
            req.KeepAlive = false;
            if (token != null && token.Length > 0)
                req.Headers["Authorization"] = "Bearer " + token;

            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream s = resp.GetResponseStream())
            using (MemoryStream ms = new MemoryStream())
            {
                byte[] buf = new byte[16384];
                int n;
                while ((n = s.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
                return ms.ToArray();
            }
        }

        // ================= 其他 =================
        void SaveAs()
        {
            if (lastBytes == null) return;
            SaveFileDialog dlg = new SaveFileDialog();
            dlg.Filter = "PNG 图片|*.png|JPEG 图片|*.jpg";
            dlg.FileName = "AI图片_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".png";
            dlg.InitialDirectory = OutDir;
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                try
                {
                    if (dlg.FileName.ToLower().EndsWith(".jpg"))
                    {
                        using (MemoryStream ms = new MemoryStream(lastBytes))
                        using (Image img = Image.FromStream(ms))
                            img.Save(dlg.FileName, ImageFormat.Jpeg);
                    }
                    else File.WriteAllBytes(dlg.FileName, lastBytes);
                    lblStatus.Text = "已另存为：" + dlg.FileName;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "保存失败：" + ex.Message, "错误",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        void OpenFolder()
        {
            try { Process.Start("explorer.exe", "\"" + OutDir + "\""); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message); }
        }
    }

    static class Program
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            ServicePointManager.Expect100Continue = false;

            if (args != null && args.Length >= 2 && args[0] == "-selftest")
            {
                try
                {
                    GenRequest req = new GenRequest();
                    req.Prompt = "cyberpunk city at night, neon lights, rain";
                    req.Style = "cyberpunk";
                    req.Width = 768;
                    req.Height = 768;
                    req.Count = 1;
                    req.Token = "";
                    byte[] data = (byte[])typeof(MainForm).GetMethod("DownloadWithRetry",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
                        .Invoke(null, new object[] { req, "" });
                    File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(args[1]), "selftest.png"), data);
                    File.WriteAllText(args[1], "OK " + data.Length + " bytes", new UTF8Encoding(true));
                    Environment.Exit(0);
                }
                catch (Exception ex)
                {
                    Exception inner = ex;
                    while (inner.InnerException != null) inner = inner.InnerException;
                    File.WriteAllText(args[1],
                        "FAIL " + inner.GetType().Name + ": " + inner.Message,
                        new UTF8Encoding(true));
                    Environment.Exit(1);
                }
            }

            try { SetProcessDPIAware(); }
            catch { }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // 自动化自测模式：无限作图.exe -auto "提示词"
            if (args != null && args.Length >= 2 && args[0] == "-auto")
            {
                MainForm f = new MainForm();
                f.SetAutoPrompt(args[1]);
                int si;
                if (args.Length >= 3 && int.TryParse(args[2], out si)) f.SetAutoStyle(si);
                Application.Run(f);
                return;
            }

            Application.Run(new MainForm());
        }
    }
}
