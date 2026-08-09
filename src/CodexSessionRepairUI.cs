using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace CodexSessionRepairUI
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    internal sealed class MainForm : Form
    {
        private readonly TextBox sessionIdBox;
        private readonly Button repairButton;
        private readonly Button emergencyCompactButton;
        private readonly Button openBackupButton;
        private readonly TextBox logBox;
        private string lastBackupPath;

        public MainForm()
        {
            Text = "Codex 会话修复工具";
            ClientSize = new Size(720, 430);
            MinimumSize = new Size(650, 390);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
            AutoScaleMode = AutoScaleMode.Dpi;

            Label title = new Label();
            title.Text = "修复第三方模型导致的 Codex 会话兼容错误";
            title.Font = new Font(Font.FontFamily, 14F, FontStyle.Bold);
            title.AutoSize = true;
            title.Location = new Point(22, 20);
            Controls.Add(title);

            Label hint = new Label();
            hint.Text = "输入会话 ID。修复前请完全退出 Codex；程序会先创建备份。";
            hint.AutoSize = true;
            hint.ForeColor = Color.DimGray;
            hint.Location = new Point(24, 58);
            Controls.Add(hint);

            Label idLabel = new Label();
            idLabel.Text = "会话 ID";
            idLabel.AutoSize = true;
            idLabel.Location = new Point(24, 96);
            Controls.Add(idLabel);

            sessionIdBox = new TextBox();
            sessionIdBox.Location = new Point(90, 91);
            sessionIdBox.Size = new Size(330, 26);
            sessionIdBox.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(sessionIdBox);

            repairButton = new Button();
            repairButton.Text = "查找并修复";
            repairButton.Location = new Point(434, 89);
            repairButton.Size = new Size(120, 30);
            repairButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            repairButton.Click += RepairButton_Click;
            Controls.Add(repairButton);

            emergencyCompactButton = new Button();
            emergencyCompactButton.Text = "紧急压缩预览";
            emergencyCompactButton.Location = new Point(564, 89);
            emergencyCompactButton.Size = new Size(125, 30);
            emergencyCompactButton.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            emergencyCompactButton.Click += EmergencyCompactButton_Click;
            Controls.Add(emergencyCompactButton);

            logBox = new TextBox();
            logBox.Location = new Point(24, 139);
            logBox.Size = new Size(665, 224);
            logBox.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            logBox.Multiline = true;
            logBox.ReadOnly = true;
            logBox.ScrollBars = ScrollBars.Vertical;
            logBox.BackColor = Color.White;
            Controls.Add(logBox);

            openBackupButton = new Button();
            openBackupButton.Text = "打开备份位置";
            openBackupButton.Location = new Point(544, 378);
            openBackupButton.Size = new Size(145, 30);
            openBackupButton.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            openBackupButton.Enabled = false;
            openBackupButton.Click += OpenBackupButton_Click;
            Controls.Add(openBackupButton);

            Label footer = new Label();
            footer.Text = "修复 reasoning.content 数组及 web_search_call 的错误 ID 前缀。";
            footer.AutoSize = true;
            footer.ForeColor = Color.DimGray;
            footer.Location = new Point(24, 386);
            footer.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            Controls.Add(footer);

            AcceptButton = repairButton;
        }

        private void RepairButton_Click(object sender, EventArgs e)
        {
            repairButton.Enabled = false;
            emergencyCompactButton.Enabled = false;
            openBackupButton.Enabled = false;
            lastBackupPath = null;
            logBox.Clear();

            try
            {
                string selectedPath = ResolveSessionPath();
                if (selectedPath == null) return;

                AppendLog("找到文件：" + selectedPath);
                RepairResult result = SessionRepairer.Repair(selectedPath);

                if (result.ChangedCount == 0)
                {
                    AppendLog("没有发现已知的不兼容记录。文件未修改。");
                    MessageBox.Show(this, "没有发现需要修复的异常记录。", "无需修复", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                lastBackupPath = result.BackupPath;
                openBackupButton.Enabled = true;
                AppendLog("异常行号：" + string.Join(", ", result.AffectedLines.Select(n => n.ToString()).ToArray()));
                AppendLog("reasoning.content 修复：" + result.ReasoningContentCount + " 条");
                AppendLog("web_search_call ID 修复：" + result.WebSearchIdCount + " 条");
                AppendLog("备份文件：" + result.BackupPath);
                AppendLog("修复完成，共处理 " + result.ChangedCount + " 条记录。");
                MessageBox.Show(this, "会话修复成功。现在可以重新打开 Codex 并继续该会话。", "修复成功", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                AppendLog("错误：" + ex.Message);
                MessageBox.Show(this, ex.Message, "修复失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                repairButton.Enabled = true;
                emergencyCompactButton.Enabled = true;
            }
        }

        private void EmergencyCompactButton_Click(object sender, EventArgs e)
        {
            repairButton.Enabled = false;
            emergencyCompactButton.Enabled = false;
            openBackupButton.Enabled = false;
            lastBackupPath = null;
            logBox.Clear();

            try
            {
                string selectedPath = ResolveSessionPath();
                if (selectedPath == null) return;

                AppendLog("正在分析紧急压缩方案：" + selectedPath);
                EmergencyCompactionPlan plan = EmergencyCompactor.CreatePlan(selectedPath, 24, 120000, 600);
                AppendLog("分析完成：最近压缩点第 " + plan.LastCompactionLine + " 行，之后共有 " + plan.RecordsAfterCompaction + " 条记录。");

                using (EmergencyPreviewForm preview = new EmergencyPreviewForm(plan))
                {
                    if (preview.ShowDialog(this) != DialogResult.OK)
                    {
                        AppendLog("已取消紧急压缩，未修改任何文件。");
                        return;
                    }
                }

                EmergencyCompactionResult result = EmergencyCompactor.Apply(plan);
                lastBackupPath = result.BackupPath;
                openBackupButton.Enabled = true;
                AppendLog("紧急压缩检查点已追加到文件末尾。");
                AppendLog("新上下文包含：旧压缩状态 " + (plan.BaseCompactionIncluded ? "1" : "0") + " 项、本地摘要 1 项、最近消息 " + plan.RecentMessages.Count + " 项。");
                AppendLog("备份文件：" + result.BackupPath);
                MessageBox.Show(this, "紧急本地压缩完成。现在可以重新打开 Codex 并继续该会话。", "压缩完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                AppendLog("错误：" + ex.Message);
                MessageBox.Show(this, ex.Message, "紧急压缩失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                repairButton.Enabled = true;
                emergencyCompactButton.Enabled = true;
            }
        }

        private string ResolveSessionPath()
        {
            Guid sessionGuid;
            string sessionId = sessionIdBox.Text.Trim();
            if (!Guid.TryParseExact(sessionId, "D", out sessionGuid))
            {
                throw new InvalidOperationException("会话 ID 格式不正确。请输入完整的 UUID，例如：019fe1f5-cb0a-70d0-b0a8-44db1f1f4a58");
            }

            if (Process.GetProcessesByName("Codex").Length > 0)
            {
                throw new InvalidOperationException("检测到 Codex 仍在运行。请完全退出 Codex，然后保持本工具打开并再次点击。");
            }

            AppendLog("正在查找会话：" + sessionId);
            List<string> matches = FindSessionFiles(sessionId);
            if (matches.Count == 0)
            {
                throw new FileNotFoundException("没有找到对应的 rollout JSONL 会话文件。");
            }

            if (matches.Count == 1) return matches[0];

            using (FileSelectionForm picker = new FileSelectionForm(matches))
            {
                if (picker.ShowDialog(this) != DialogResult.OK)
                {
                    AppendLog("已取消，未修改任何文件。");
                    return null;
                }
                return picker.SelectedPath;
            }
        }

        private static List<string> FindSessionFiles(string sessionId)
        {
            string codexRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");
            string[] roots =
            {
                Path.Combine(codexRoot, "sessions"),
                Path.Combine(codexRoot, "archived_sessions")
            };

            List<string> matches = new List<string>();
            foreach (string root in roots)
            {
                if (!Directory.Exists(root))
                {
                    continue;
                }

                foreach (string path in Directory.EnumerateFiles(root, "*" + sessionId + "*.jsonl", SearchOption.AllDirectories))
                {
                    string name = Path.GetFileName(path);
                    if (name.IndexOf(".bak", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        name.IndexOf(".repairing", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        continue;
                    }
                    matches.Add(path);
                }
            }

            return matches.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private void OpenBackupButton_Click(object sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(lastBackupPath) && File.Exists(lastBackupPath))
            {
                Process.Start("explorer.exe", "/select,\"" + lastBackupPath + "\"");
            }
        }

        private void AppendLog(string message)
        {
            logBox.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + message + Environment.NewLine);
        }
    }

    internal sealed class FileSelectionForm : Form
    {
        private readonly ListBox listBox;
        public string SelectedPath { get; private set; }

        public FileSelectionForm(IList<string> paths)
        {
            Text = "选择要修复的会话文件";
            ClientSize = new Size(760, 300);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Microsoft YaHei UI", 9F);

            Label label = new Label();
            label.Text = "发现多个同 ID 文件，请选择一个：";
            label.AutoSize = true;
            label.Location = new Point(16, 16);
            Controls.Add(label);

            listBox = new ListBox();
            listBox.Location = new Point(16, 45);
            listBox.Size = new Size(728, 190);
            listBox.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            foreach (string path in paths)
            {
                listBox.Items.Add(path);
            }
            if (listBox.Items.Count > 0)
            {
                listBox.SelectedIndex = 0;
            }
            Controls.Add(listBox);

            Button ok = new Button();
            ok.Text = "确定";
            ok.Location = new Point(570, 252);
            ok.Size = new Size(80, 30);
            ok.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            ok.Click += delegate
            {
                if (listBox.SelectedItem != null)
                {
                    SelectedPath = listBox.SelectedItem.ToString();
                    DialogResult = DialogResult.OK;
                    Close();
                }
            };
            Controls.Add(ok);

            Button cancel = new Button();
            cancel.Text = "取消";
            cancel.Location = new Point(664, 252);
            cancel.Size = new Size(80, 30);
            cancel.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
        }
    }

    internal sealed class EmergencyPreviewForm : Form
    {
        public EmergencyPreviewForm(EmergencyCompactionPlan plan)
        {
            Text = "紧急本地压缩预览";
            ClientSize = new Size(900, 650);
            MinimumSize = new Size(760, 560);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Microsoft YaHei UI", 9F);

            Label title = new Label();
            title.Text = "预览：模型上下文将保留和舍弃的记录";
            title.Font = new Font(Font.FontFamily, 13F, FontStyle.Bold);
            title.AutoSize = true;
            title.Location = new Point(16, 14);
            Controls.Add(title);

            Label stats = new Label();
            stats.Text = "最近压缩点：第 " + plan.LastCompactionLine + " 行    之后记录：" + plan.RecordsAfterCompaction +
                         "    新重放项：" + plan.ReplacementHistory.Count + "    预计文本：" + FormatNumber(plan.EstimatedReplacementChars) + " 字符";
            stats.AutoSize = true;
            stats.ForeColor = Color.DimGray;
            stats.Location = new Point(18, 47);
            Controls.Add(stats);

            TabControl tabs = new TabControl();
            tabs.Location = new Point(16, 76);
            tabs.Size = new Size(868, 470);
            tabs.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            TabPage keepTab = new TabPage("将保留");
            TextBox keepText = CreatePreviewTextBox(BuildKeepPreview(plan));
            keepTab.Controls.Add(keepText);
            tabs.TabPages.Add(keepTab);

            TabPage discardTab = new TabPage("将从模型上下文舍弃");
            TextBox discardText = CreatePreviewTextBox(BuildDiscardPreview(plan));
            discardTab.Controls.Add(discardText);
            tabs.TabPages.Add(discardTab);
            Controls.Add(tabs);

            Label warning = new Label();
            warning.Text = "注意：原始 JSONL 历史不会被删除，并会创建完整备份；但模型后续只会收到新的精简上下文。";
            warning.AutoSize = true;
            warning.ForeColor = Color.DarkRed;
            warning.Location = new Point(18, 558);
            warning.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            Controls.Add(warning);

            CheckBox confirm = new CheckBox();
            confirm.Text = "我已查看预览并同意执行紧急本地压缩";
            confirm.AutoSize = true;
            confirm.Location = new Point(18, 596);
            confirm.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            Controls.Add(confirm);

            Button apply = new Button();
            apply.Text = "创建备份并执行";
            apply.Location = new Point(672, 590);
            apply.Size = new Size(120, 34);
            apply.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            apply.Enabled = false;
            apply.Click += delegate
            {
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(apply);
            confirm.CheckedChanged += delegate { apply.Enabled = confirm.Checked; };

            Button cancel = new Button();
            cancel.Text = "取消";
            cancel.Location = new Point(804, 590);
            cancel.Size = new Size(80, 34);
            cancel.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);
            CancelButton = cancel;
        }

        private static TextBox CreatePreviewTextBox(string text)
        {
            TextBox box = new TextBox();
            box.Dock = DockStyle.Fill;
            box.Multiline = true;
            box.ReadOnly = true;
            box.ScrollBars = ScrollBars.Both;
            box.WordWrap = false;
            box.Font = new Font("Consolas", 9F);
            box.BackColor = Color.White;
            box.Text = text;
            return box;
        }

        private static string BuildKeepPreview(EmergencyCompactionPlan plan)
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine("[保留 1] 最近一次服务端压缩状态：" + (plan.BaseCompactionIncluded ? "1 项" : "未找到"));
            text.AppendLine("[保留 2] 本地提取式摘要：覆盖 " + plan.SummarySourceMessageCount + " 条较早可见消息，共 " + FormatNumber(plan.SummaryText.Length) + " 字符");
            text.AppendLine("[保留 3] 最近可见消息原文：" + plan.RecentMessages.Count + " 条");
            text.AppendLine();
            text.AppendLine("最近消息预览：");
            foreach (EmergencyMessageInfo message in plan.RecentMessages)
            {
                string preview = message.Text.Replace("\r", " ").Replace("\n", " ");
                if (preview.Length > 220) preview = preview.Substring(0, 220) + "...";
                text.AppendLine("  第 " + message.LineNumber + " 行 [" + message.Role + "] " + preview);
            }
            return text.ToString();
        }

        private static string BuildDiscardPreview(EmergencyCompactionPlan plan)
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine("以下记录只会从后续模型重放上下文中舍弃；原始文件和备份仍保留它们。");
            text.AppendLine();
            text.AppendLine("最近压缩点之后的原始记录：" + plan.RecordsAfterCompaction);
            text.AppendLine("其中 response_item：" + plan.ResponseItemsAfterCompaction);
            text.AppendLine();
            text.AppendLine("response_item 类型统计：");
            foreach (KeyValuePair<string, int> pair in plan.ResponseItemTypeCounts.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                text.AppendLine("  " + pair.Key.PadRight(28) + pair.Value);
            }
            text.AppendLine();
            text.AppendLine("工具调用、工具输出、reasoning、旧环境注入和重复 token/event 记录不会逐条重放。");
            text.AppendLine("较早的用户/助手可见消息会转成有长度上限的提取式摘要；最近消息保留原文。附件和图片不会进入本地摘要。");
            return text.ToString();
        }

        private static string FormatNumber(long value)
        {
            return value.ToString("N0");
        }
    }

    internal sealed class EmergencyMessageInfo
    {
        public int LineNumber { get; set; }
        public string Role { get; set; }
        public string Text { get; set; }
    }

    internal sealed class EmergencyCompactionPlan
    {
        public string SourcePath { get; set; }
        public long SourceLength { get; set; }
        public DateTime SourceLastWriteUtc { get; set; }
        public int SourceLineCount { get; set; }
        public int LastCompactionLine { get; set; }
        public int RecordsAfterCompaction { get; set; }
        public int ResponseItemsAfterCompaction { get; set; }
        public bool BaseCompactionIncluded { get; set; }
        public int SummarySourceMessageCount { get; set; }
        public string SummaryText { get; set; }
        public long EstimatedReplacementChars { get; set; }
        public List<EmergencyMessageInfo> RecentMessages { get; set; }
        public Dictionary<string, int> ResponseItemTypeCounts { get; set; }
        public List<object> ReplacementHistory { get; set; }
    }

    internal sealed class EmergencyCompactionResult
    {
        public string BackupPath { get; set; }
    }

    internal static class EmergencyCompactor
    {
        public static EmergencyCompactionPlan CreatePlan(string path, int recentMessageLimit, int summaryCharLimit, int perMessageCharLimit)
        {
            JavaScriptSerializer serializer = CreateSerializer();
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            int lastCompactionIndex = -1;
            Dictionary<string, object> lastCompactedRecord = null;

            for (int i = 0; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                Dictionary<string, object> record = DeserializeRecord(serializer, lines[i], i + 1);
                object type;
                if (record.TryGetValue("type", out type) && string.Equals(type as string, "compacted", StringComparison.Ordinal))
                {
                    lastCompactionIndex = i;
                    lastCompactedRecord = record;
                }
            }

            int startIndex = lastCompactionIndex + 1;
            List<EmergencyMessageInfo> visibleMessages = new List<EmergencyMessageInfo>();
            Dictionary<string, int> typeCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            int responseItemCount = 0;

            for (int i = startIndex; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                Dictionary<string, object> record = DeserializeRecord(serializer, lines[i], i + 1);
                object recordTypeValue;
                if (!record.TryGetValue("type", out recordTypeValue)) continue;
                string recordType = recordTypeValue as string;

                object payloadValue;
                Dictionary<string, object> payload = record.TryGetValue("payload", out payloadValue)
                    ? payloadValue as Dictionary<string, object>
                    : null;
                if (payload == null) continue;

                object payloadTypeValue;
                string payloadType = payload.TryGetValue("type", out payloadTypeValue) ? payloadTypeValue as string : null;
                if (string.Equals(recordType, "response_item", StringComparison.Ordinal))
                {
                    responseItemCount++;
                    string key = string.IsNullOrEmpty(payloadType) ? "(unknown)" : payloadType;
                    if (!typeCounts.ContainsKey(key)) typeCounts[key] = 0;
                    typeCounts[key]++;
                }

                if (string.Equals(recordType, "event_msg", StringComparison.Ordinal) &&
                    (string.Equals(payloadType, "user_message", StringComparison.Ordinal) || string.Equals(payloadType, "agent_message", StringComparison.Ordinal)))
                {
                    object messageValue;
                    string message = payload.TryGetValue("message", out messageValue) ? messageValue as string : null;
                    if (!string.IsNullOrWhiteSpace(message))
                    {
                        visibleMessages.Add(new EmergencyMessageInfo
                        {
                            LineNumber = i + 1,
                            Role = string.Equals(payloadType, "user_message", StringComparison.Ordinal) ? "user" : "assistant",
                            Text = message
                        });
                    }
                }
            }

            int recentStart = Math.Max(0, visibleMessages.Count - recentMessageLimit);
            List<EmergencyMessageInfo> olderMessages = visibleMessages.Take(recentStart).ToList();
            List<EmergencyMessageInfo> recentMessages = visibleMessages.Skip(recentStart).ToList();
            string summary = BuildSummary(olderMessages, summaryCharLimit, perMessageCharLimit);

            List<object> replacementHistory = new List<object>();
            Dictionary<string, object> baseCompaction = FindBaseCompaction(lastCompactedRecord);
            if (baseCompaction != null) replacementHistory.Add(baseCompaction);
            replacementHistory.Add(CreateMessage("user", "input_text", summary));
            foreach (EmergencyMessageInfo message in recentMessages)
            {
                replacementHistory.Add(CreateMessage(message.Role, message.Role == "assistant" ? "output_text" : "input_text", message.Text));
            }

            long estimatedChars = 0;
            foreach (object item in replacementHistory) estimatedChars += serializer.Serialize(item).Length;
            FileInfo info = new FileInfo(path);
            return new EmergencyCompactionPlan
            {
                SourcePath = path,
                SourceLength = info.Length,
                SourceLastWriteUtc = info.LastWriteTimeUtc,
                SourceLineCount = lines.Length,
                LastCompactionLine = lastCompactionIndex + 1,
                RecordsAfterCompaction = lines.Length - startIndex,
                ResponseItemsAfterCompaction = responseItemCount,
                BaseCompactionIncluded = baseCompaction != null,
                SummarySourceMessageCount = olderMessages.Count,
                SummaryText = summary,
                EstimatedReplacementChars = estimatedChars,
                RecentMessages = recentMessages,
                ResponseItemTypeCounts = typeCounts,
                ReplacementHistory = replacementHistory
            };
        }

        public static EmergencyCompactionResult Apply(EmergencyCompactionPlan plan)
        {
            FileInfo current = new FileInfo(plan.SourcePath);
            if (!current.Exists || current.Length != plan.SourceLength || current.LastWriteTimeUtc != plan.SourceLastWriteUtc)
            {
                throw new IOException("预览后会话文件发生了变化。为避免覆盖新内容，请重新打开预览。 ");
            }

            JavaScriptSerializer serializer = CreateSerializer();
            string timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
            string backupPath = plan.SourcePath + "." + timestamp + ".emergency-compact.bak";
            string temporaryPath = plan.SourcePath + "." + timestamp + ".emergency-compact.repairing";
            File.Copy(plan.SourcePath, backupPath, false);

            Dictionary<string, object> compactPayload = new Dictionary<string, object>();
            compactPayload["message"] = "";
            compactPayload["replacement_history"] = plan.ReplacementHistory.ToArray();
            Dictionary<string, object> compactRecord = new Dictionary<string, object>();
            compactRecord["timestamp"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
            compactRecord["type"] = "compacted";
            compactRecord["payload"] = compactPayload;

            Dictionary<string, object> contextPayload = new Dictionary<string, object>();
            contextPayload["type"] = "context_compacted";
            Dictionary<string, object> contextRecord = new Dictionary<string, object>();
            contextRecord["timestamp"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ");
            contextRecord["type"] = "event_msg";
            contextRecord["payload"] = contextPayload;

            string compactJson = serializer.Serialize(compactRecord);
            string contextJson = serializer.Serialize(contextRecord);
            DeserializeRecord(serializer, compactJson, plan.SourceLineCount + 1);
            DeserializeRecord(serializer, contextJson, plan.SourceLineCount + 2);

            try
            {
                File.Copy(plan.SourcePath, temporaryPath, false);
                EnsureTrailingNewline(temporaryPath);
                using (StreamWriter writer = new StreamWriter(temporaryPath, true, new UTF8Encoding(false)))
                {
                    writer.WriteLine(compactJson);
                    writer.WriteLine(contextJson);
                }

                string[] tail = File.ReadAllLines(temporaryPath, Encoding.UTF8);
                if (tail.Length < 2 || tail[tail.Length - 2] != compactJson || tail[tail.Length - 1] != contextJson)
                {
                    throw new InvalidDataException("临时文件末尾验证失败，原文件未替换。");
                }

                File.Copy(temporaryPath, plan.SourcePath, true);
                File.Delete(temporaryPath);
            }
            catch
            {
                if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
                throw;
            }

            return new EmergencyCompactionResult { BackupPath = backupPath };
        }

        private static string BuildSummary(List<EmergencyMessageInfo> messages, int totalLimit, int perMessageLimit)
        {
            List<string> entries = new List<string>();
            int used = 0;
            for (int i = messages.Count - 1; i >= 0; i--)
            {
                string value = messages[i].Text.Replace("\0", "");
                if (value.Length > perMessageLimit) value = value.Substring(0, perMessageLimit) + "...";
                string entry = "[line " + messages[i].LineNumber + "][" + messages[i].Role + "]\n" + value + "\n";
                if (used + entry.Length > totalLimit) break;
                entries.Add(entry);
                used += entry.Length;
            }
            entries.Reverse();

            int omitted = messages.Count - entries.Count;
            StringBuilder summary = new StringBuilder();
            summary.AppendLine("[Local emergency compaction summary]");
            summary.AppendLine("The original transcript remains stored locally, but detailed tool calls and outputs are not replayed.");
            if (omitted > 0) summary.AppendLine("Older visible messages omitted because of the local summary limit: " + omitted);
            summary.AppendLine("Extracted visible conversation follows:");
            summary.AppendLine();
            foreach (string entry in entries) summary.Append(entry);
            return summary.ToString();
        }

        private static Dictionary<string, object> FindBaseCompaction(Dictionary<string, object> compactedRecord)
        {
            if (compactedRecord == null) return null;
            object payloadValue;
            Dictionary<string, object> payload = compactedRecord.TryGetValue("payload", out payloadValue)
                ? payloadValue as Dictionary<string, object>
                : null;
            if (payload == null) return null;
            object historyValue;
            if (!payload.TryGetValue("replacement_history", out historyValue)) return null;
            object[] history = historyValue as object[];
            if (history == null) return null;
            for (int i = history.Length - 1; i >= 0; i--)
            {
                Dictionary<string, object> item = history[i] as Dictionary<string, object>;
                object type;
                if (item != null && item.TryGetValue("type", out type) && string.Equals(type as string, "compaction", StringComparison.Ordinal))
                {
                    return item;
                }
            }
            return null;
        }

        private static Dictionary<string, object> CreateMessage(string role, string contentType, string text)
        {
            Dictionary<string, object> content = new Dictionary<string, object>();
            content["type"] = contentType;
            content["text"] = text;
            Dictionary<string, object> message = new Dictionary<string, object>();
            message["type"] = "message";
            message["role"] = role;
            message["content"] = new object[] { content };
            return message;
        }

        private static Dictionary<string, object> DeserializeRecord(JavaScriptSerializer serializer, string json, int lineNumber)
        {
            try
            {
                Dictionary<string, object> record = serializer.DeserializeObject(json) as Dictionary<string, object>;
                if (record == null) throw new InvalidDataException();
                return record;
            }
            catch (Exception ex)
            {
                throw new InvalidDataException("第 " + lineNumber + " 行不是有效 JSON 对象。", ex);
            }
        }

        private static void EnsureTrailingNewline(string path)
        {
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                if (stream.Length == 0) return;
                stream.Seek(-1, SeekOrigin.End);
                int last = stream.ReadByte();
                if (last != (byte)'\n')
                {
                    stream.Seek(0, SeekOrigin.End);
                    stream.WriteByte((byte)'\r');
                    stream.WriteByte((byte)'\n');
                }
            }
        }

        private static JavaScriptSerializer CreateSerializer()
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            serializer.RecursionLimit = 512;
            return serializer;
        }
    }

    internal sealed class RepairResult
    {
        public int ChangedCount { get; set; }
        public int ReasoningContentCount { get; set; }
        public int WebSearchIdCount { get; set; }
        public int[] AffectedLines { get; set; }
        public string BackupPath { get; set; }
    }

    internal static class SessionRepairer
    {
        public static RepairResult Repair(string path)
        {
            JavaScriptSerializer serializer = CreateSerializer();
            string[] sourceLines = File.ReadAllLines(path, Encoding.UTF8);
            List<string> repairedLines = new List<string>(sourceLines.Length);
            List<int> affectedLines = new List<int>();
            int reasoningContentCount = 0;
            int webSearchIdCount = 0;

            for (int i = 0; i < sourceLines.Length; i++)
            {
                string line = sourceLines[i];
                if (string.IsNullOrWhiteSpace(line))
                {
                    repairedLines.Add(line);
                    continue;
                }

                Dictionary<string, object> record;
                try
                {
                    record = serializer.DeserializeObject(line) as Dictionary<string, object>;
                }
                catch (Exception ex)
                {
                    throw new InvalidDataException("源文件第 " + (i + 1) + " 行不是有效 JSON。未修改文件。", ex);
                }

                if (record == null)
                {
                    throw new InvalidDataException("源文件第 " + (i + 1) + " 行不是 JSON 对象。未修改文件。");
                }

                if (IsAffectedReasoningRecord(record))
                {
                    Dictionary<string, object> payload = (Dictionary<string, object>)record["payload"];
                    payload["content"] = null;
                    reasoningContentCount++;
                    if (!affectedLines.Contains(i + 1))
                    {
                        affectedLines.Add(i + 1);
                    }
                }

                if (IsInvalidWebSearchIdRecord(record))
                {
                    Dictionary<string, object> payload = (Dictionary<string, object>)record["payload"];
                    string oldId = (string)payload["id"];
                    payload["id"] = oldId.StartsWith("call_", StringComparison.Ordinal)
                        ? "ws_" + oldId.Substring("call_".Length)
                        : "ws_" + oldId;
                    webSearchIdCount++;
                    if (!affectedLines.Contains(i + 1))
                    {
                        affectedLines.Add(i + 1);
                    }
                }

                repairedLines.Add(serializer.Serialize(record));
            }

            int changedCount = reasoningContentCount + webSearchIdCount;
            if (changedCount == 0)
            {
                return new RepairResult
                {
                    ChangedCount = 0,
                    ReasoningContentCount = 0,
                    WebSearchIdCount = 0,
                    AffectedLines = new int[0],
                    BackupPath = null
                };
            }

            string timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string backupPath = path + "." + timestamp + ".bak";
            string temporaryPath = path + "." + timestamp + ".repairing";

            File.Copy(path, backupPath, false);

            try
            {
                File.WriteAllLines(temporaryPath, repairedLines.ToArray(), new UTF8Encoding(false));

                string[] validationLines = File.ReadAllLines(temporaryPath, Encoding.UTF8);
                for (int i = 0; i < validationLines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(validationLines[i]))
                    {
                        continue;
                    }

                    try
                    {
                        if (!(serializer.DeserializeObject(validationLines[i]) is Dictionary<string, object>))
                        {
                            throw new InvalidDataException();
                        }
                    }
                    catch (Exception ex)
                    {
                        throw new InvalidDataException("修复后的临时文件第 " + (i + 1) + " 行验证失败。原文件未替换。", ex);
                    }
                }

                File.Copy(temporaryPath, path, true);
                File.Delete(temporaryPath);
            }
            catch
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
                throw;
            }

            return new RepairResult
            {
                ChangedCount = changedCount,
                ReasoningContentCount = reasoningContentCount,
                WebSearchIdCount = webSearchIdCount,
                AffectedLines = affectedLines.ToArray(),
                BackupPath = backupPath
            };
        }

        private static bool IsAffectedReasoningRecord(Dictionary<string, object> record)
        {
            object typeValue;
            object payloadValue;
            if (!record.TryGetValue("type", out typeValue) || !string.Equals(typeValue as string, "response_item", StringComparison.Ordinal))
            {
                return false;
            }

            if (!record.TryGetValue("payload", out payloadValue))
            {
                return false;
            }

            Dictionary<string, object> payload = payloadValue as Dictionary<string, object>;
            if (payload == null)
            {
                return false;
            }

            object payloadType;
            object content;
            if (!payload.TryGetValue("type", out payloadType) || !string.Equals(payloadType as string, "reasoning", StringComparison.Ordinal))
            {
                return false;
            }

            if (!payload.TryGetValue("content", out content) || content == null)
            {
                return false;
            }

            return content is Array || content is ArrayList;
        }

        private static bool IsInvalidWebSearchIdRecord(Dictionary<string, object> record)
        {
            object typeValue;
            object payloadValue;
            if (!record.TryGetValue("type", out typeValue) || !string.Equals(typeValue as string, "response_item", StringComparison.Ordinal))
            {
                return false;
            }

            if (!record.TryGetValue("payload", out payloadValue))
            {
                return false;
            }

            Dictionary<string, object> payload = payloadValue as Dictionary<string, object>;
            if (payload == null)
            {
                return false;
            }

            object payloadType;
            object idValue;
            if (!payload.TryGetValue("type", out payloadType) || !string.Equals(payloadType as string, "web_search_call", StringComparison.Ordinal))
            {
                return false;
            }

            if (!payload.TryGetValue("id", out idValue))
            {
                return false;
            }

            string id = idValue as string;
            return !string.IsNullOrEmpty(id) && !id.StartsWith("ws_", StringComparison.Ordinal);
        }

        private static JavaScriptSerializer CreateSerializer()
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            serializer.RecursionLimit = 512;
            return serializer;
        }
    }
}
