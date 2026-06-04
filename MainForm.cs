using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MCA.Assistant
{
    public class MainForm : Form
    {
        private static string ModelsDirectory => Path.Combine(AppContext.BaseDirectory, "models");
        private static string SettingsPath => Path.Combine(AppContext.BaseDirectory, "assistant_settings.json");
        private static string ProgressFileName => "MCA.progress.md";
        private static string WorkspaceStateDirectoryName => ".mca";
        private static string ChatHistoryDirectoryName => "chat-history";

        private static string ChatHistoryIndexPath => Path.Combine(AppContext.BaseDirectory, "chat-history-index.json");

        private ThemedButton btnPromptEditor;
        private ComboBox modelComboBox;
        private ListBox chatHistoryListBox;
        private Panel transcriptPanel;
        private RichTextBox inputBox;
        private ThemedButton btnLoadWorkspace;
        private ThemedButton btnCreateProject;
        private ThemedButton btnSend;
        private ThemedButton btnStop;
        private ThemedButton btnClearChat;
        private ThemedButton btnCopyChat;
        private ThemedButton btnNewChat;
        private ThemedButton btnRegenerate;
        private Label workspaceLabel;
        private Label chatHistoryLabel;
        private Label typingLabel;

        private string currentWorkspaceFolder = string.Empty;
        private string currentProgressFile = string.Empty;
        private string currentWorkspaceStateFolder = string.Empty;
        private string currentChatHistoryFolder = string.Empty;
        private string currentChatHistoryFile = string.Empty;
        private bool isChatHistoryLoading;
        private bool isGenerating;
        private string? lastUserPrompt;
        private CancellationTokenSource? generationCts;
        private string? lastAssistantResponse;
        private ChatSessionRecord? currentChatSession;
        private SettingsManager settings = new SettingsManager();
        private LlamaHost? modelHost;
        private string? loadedModelPath;
        private readonly AssistantToolRegistry toolRegistry = new AssistantToolRegistry();
        private readonly System.Windows.Forms.Timer typingTimer = new System.Windows.Forms.Timer();
        private string typingBaseText = string.Empty;
        private int typingTick;

        public MainForm()
        {
            Text = "MCA Offline Coding Assistant";
            Width = 1280;
            Height = 820;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(24, 24, 28);
            ForeColor = Color.Gainsboro;
            Font = new Font("Segoe UI", 9.25F, FontStyle.Regular, GraphicsUnit.Point);
            settings = SettingsManager.Load();
            RegisterAssistantTools();
            InitializeComponents();
            LoadChatHistoryList();
        }

        private void RegisterAssistantTools()
        {
            toolRegistry
                .Register(new WorkspaceInfoTool())
                .Register(new ListDirectoryTool())
                .Register(new ReadFileTool())
                .Register(new WriteFileTool())
                .Register(new CreateFileTool())
                .Register(new CreateDirectoryTool())
                .Register(new DeletePathTool())
                .Register(new RenamePathTool())
                .Register(new CopyPathTool())
                .Register(new MovePathTool())
                .Register(new SearchTextTool())
                .Register(new LocatePathTool())
                .Register(new RunDotNetTool())
                .Register(new RunPythonTool())
                .Register(new RunPowerShellTool());
        }

        private void InitializeComponents()
        {
            var lblModel = new Label { Text = "Model:", AutoSize = true, Padding = new Padding(6, 8, 2, 6), ForeColor = Color.Gainsboro, BackColor = Color.Transparent, Font = new Font(Font, FontStyle.Bold) };
            modelComboBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 360, BackColor = Color.FromArgb(34, 34, 40), ForeColor = Color.Gainsboro, FlatStyle = FlatStyle.Flat, Font = Font };
            btnPromptEditor = CreateToolbarButton("Edit System Prompt");
            btnLoadWorkspace = CreateToolbarButton("Load Workspace");
            workspaceLabel = new Label { Text = "Workspace: none loaded", AutoSize = true, Padding = new Padding(8, 8, 6, 6), ForeColor = Color.Gainsboro, BackColor = Color.Transparent };
            chatHistoryLabel = new Label { Text = "Chats", AutoSize = true, Padding = new Padding(8, 8, 6, 6), ForeColor = Color.Gainsboro, BackColor = Color.Transparent, Font = new Font(Font, FontStyle.Bold) };
            chatHistoryListBox = new ListBox
            {
                Dock = DockStyle.Fill,
                IntegralHeight = false,
                HorizontalScrollbar = true,
                BackColor = Color.FromArgb(30, 30, 35),
                ForeColor = Color.Gainsboro,
                BorderStyle = BorderStyle.FixedSingle,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 32,
                Font = Font
            };
            transcriptPanel = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = Color.FromArgb(18, 18, 22),
                Padding = new Padding(12)
            };
            inputBox = new RichTextBox
            {
                Dock = DockStyle.Fill,
                Height = 96,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(30, 30, 35),
                ForeColor = Color.Gainsboro,
                Font = new Font("Segoe UI", 10F, FontStyle.Regular, GraphicsUnit.Point),
                DetectUrls = false,
                AcceptsTab = true,
                WordWrap = true,
                ScrollBars = RichTextBoxScrollBars.Vertical
            };
            btnCreateProject = CreateComposerButton("Load Workspace");
            btnSend = CreateComposerButton("Send");
            btnStop = new ThemedButton { Text = "Stop", AutoSize = true, Enabled = false, Visible = false };
            btnClearChat = CreateToolbarButton("Clear");
            btnCopyChat = CreateToolbarButton("Copy");
            btnNewChat = CreateToolbarButton("New Chat");
            btnRegenerate = CreateToolbarButton("Regenerate");
            typingLabel = new Label { Text = "", AutoSize = true, Padding = new Padding(6), ForeColor = Color.LightSteelBlue, BackColor = Color.Transparent, Visible = false };
            typingTimer.Interval = 350;
            typingTimer.Tick += (_, _) => AnimateTypingIndicator();

            PopulateModelSelector();

            var mainTable = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, BackColor = Color.FromArgb(24, 24, 28), Padding = new Padding(10, 10, 10, 8) };
            mainTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            mainTable.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            mainTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var topFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                BackColor = Color.FromArgb(24, 24, 28),
                Padding = new Padding(6, 10, 6, 10),
                Margin = Padding.Empty
            };
            topFlow.Controls.Add(lblModel);
            topFlow.Controls.Add(modelComboBox);
            topFlow.Controls.Add(btnPromptEditor);
            topFlow.Controls.Add(btnLoadWorkspace);
            topFlow.Controls.Add(btnNewChat);
            topFlow.Controls.Add(btnRegenerate);
            topFlow.Controls.Add(btnClearChat);
            topFlow.Controls.Add(btnCopyChat);
            topFlow.Controls.Add(btnStop);
            topFlow.Controls.Add(workspaceLabel);

            var historyPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 8, 8, 8), BackColor = Color.FromArgb(24, 24, 28), AutoScroll = false };
            var historyLayout = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = false, ColumnCount = 1, RowCount = 2, BackColor = Color.FromArgb(24, 24, 28), Margin = Padding.Empty, Padding = Padding.Empty };
            historyLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            historyLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            historyLayout.Controls.Add(chatHistoryLabel, 0, 0);
            historyLayout.Controls.Add(chatHistoryListBox, 0, 1);
            historyPanel.Controls.Add(historyLayout);

            var rightPanel = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1, BackColor = Color.FromArgb(24, 24, 28), Margin = Padding.Empty, Padding = Padding.Empty };
            rightPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rightPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            rightPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rightPanel.Controls.Add(typingLabel, 0, 0);
            rightPanel.Controls.Add(transcriptPanel, 0, 1);

            var bottomTable = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, AutoSize = true, BackColor = Color.FromArgb(24, 24, 28), Margin = Padding.Empty, Padding = new Padding(0, 8, 0, 0) };
            bottomTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            bottomTable.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottomTable.Controls.Add(inputBox, 0, 0);
            bottomTable.Controls.Add(btnSend, 1, 0);

            rightPanel.Controls.Add(bottomTable, 0, 2);

            var contentLayout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Color.FromArgb(24, 24, 28), Margin = Padding.Empty, Padding = new Padding(0, 0, 0, 6) };
            contentLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260F));
            contentLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            contentLayout.Controls.Add(historyPanel, 0, 0);
            contentLayout.Controls.Add(rightPanel, 1, 0);

            mainTable.Controls.Add(topFlow, 0, 0);
            mainTable.Controls.Add(contentLayout, 0, 1);
            mainTable.Controls.Add(new Panel { Dock = DockStyle.Fill, Height = 1, BackColor = Color.FromArgb(40, 40, 44) }, 0, 2);

            Controls.Add(mainTable);

            btnPromptEditor.Click += BtnPromptEditor_Click;
            btnLoadWorkspace.Click += BtnLoadWorkspace_Click;
            btnNewChat.Click += (_, _) => StartNewChatHistory();
            btnRegenerate.Click += BtnRegenerate_Click;
            btnClearChat.Click += (_, _) => ClearCurrentChatView();
            btnCopyChat.Click += (_, _) => CopyCurrentChat();
            btnCreateProject.Click += BtnCreateProject_Click;
            btnSend.Click += BtnRunPrompt_Click;
            btnStop.Click += BtnStop_Click;
            inputBox.KeyDown += InputBox_KeyDown;
            chatHistoryListBox.SelectedIndexChanged += ChatHistoryListBox_SelectedIndexChanged;
            chatHistoryListBox.DrawItem += ChatHistoryListBox_DrawItem;
            transcriptPanel.Resize += (_, _) => RefreshTranscriptBubbleWidths();
            Resize += (_, _) => RefreshTranscriptBubbleWidths();
        }

        private ThemedButton CreateToolbarButton(string text)
        {
            var button = new ThemedButton
            {
                Text = text,
                AutoSize = true,
                BackColor = Color.FromArgb(40, 40, 46),
                ForeColor = Color.Gainsboro,
                Margin = new Padding(4, 0, 4, 0),
                Padding = new Padding(10, 4, 10, 4)
            };
            return button;
        }

        private ThemedButton CreateComposerButton(string text)
        {
            var button = new ThemedButton
            {
                Text = text,
                AutoSize = true,
                BackColor = Color.FromArgb(52, 52, 60),
                ForeColor = Color.Gainsboro,
                Margin = new Padding(8, 0, 0, 0),
                Padding = new Padding(12, 6, 12, 6)
            };
            return button;
        }

        private void ChatHistoryListBox_DrawItem(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= chatHistoryListBox.Items.Count)
            {
                return;
            }

            var item = chatHistoryListBox.Items[e.Index] as ChatHistoryCatalogItem;
            var selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            var background = selected ? Color.FromArgb(58, 92, 140) : (e.Index % 2 == 0 ? Color.FromArgb(28, 28, 34) : Color.FromArgb(31, 31, 37));
            var foreground = selected ? Color.WhiteSmoke : Color.Gainsboro;

            using var backgroundBrush = new SolidBrush(background);
            using var textBrush = new SolidBrush(foreground);
            e.Graphics.FillRectangle(backgroundBrush, e.Bounds);

            if (item != null)
            {
                var text = item.DisplayName;
                var textRect = new Rectangle(e.Bounds.X + 8, e.Bounds.Y + 5, e.Bounds.Width - 16, e.Bounds.Height - 10);
                TextRenderer.DrawText(e.Graphics, text, Font, textRect, foreground, TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter);
            }

            e.DrawFocusRectangle();
        }

        private void InputBox_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && !e.Shift)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
                _ = BtnRunPromptAsync();
            }
        }

        private async void BtnRunPrompt_Click(object? sender, EventArgs e)
        {
            await BtnRunPromptAsync();
        }

        private async Task BtnRunPromptAsync()
        {
            if (isGenerating)
            {
                return;
            }

            var input = inputBox.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(input))
            {
                return;
            }

            if (TryHandleWorkspaceCommand(input))
            {
                inputBox.Clear();
                return;
            }

            var modelPath = GetSelectedModelPath();
            if (string.IsNullOrEmpty(modelPath) || !File.Exists(modelPath))
            {
                MessageBox.Show(this, $"No selected model found in {ModelsDirectory}.", "Model Missing", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(currentWorkspaceFolder))
            {
                MessageBox.Show(this, "Load a workspace first so the chat can be saved into that project folder.", "Workspace needed", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (string.IsNullOrWhiteSpace(currentChatHistoryFile))
            {
                StartNewChatHistory();
            }

            var sysPrompt = GetSystemPrompt();

            lastUserPrompt = input;
            AppendChatEntry("User", input, DateTime.Now, true, saveToHistory: true);
            AppendWorkspaceProgress($"- User asked: {EscapeMarkdown(input)}\n");
            inputBox.Clear();

            isGenerating = true;
            SetBusyState(true);
            ShowTypingIndicator("Preparing response...");

            generationCts?.Cancel();
            generationCts = new CancellationTokenSource();
            var token = generationCts.Token;

            try
            {
                ShowTypingIndicator("Loading model...");
                var host = EnsureModelHost(modelPath);
                if (host == null)
                {
                    AppendSystemMessage($"Failed to load model: {modelHost?.LastError ?? "Unknown error"}");
                    return;
                }

                ShowTypingIndicator("Generating response...");
                var resp = await RunModelWithToolsAsync(host, sysPrompt, input, token);
                if (token.IsCancellationRequested)
                {
                    AppendSystemMessage("Generation stopped.");
                    return;
                }

                resp = SanitizeModelResponse(resp);
                lastAssistantResponse = resp;
                AppendChatEntry("Assistant", resp, DateTime.Now, false, saveToHistory: true);
                AppendWorkspaceProgress($"- Assistant replied: {EscapeMarkdown(resp)}\n");
            }
            catch (OperationCanceledException)
            {
                AppendSystemMessage("Generation stopped.");
            }
            catch (Exception ex)
            {
                AppendSystemMessage($"Generation failed: {ex.Message}");
            }
            finally
            {
                isGenerating = false;
                ShowTypingIndicator(string.Empty);
                SetBusyState(false);
            }
        }

        private async void BtnRegenerate_Click(object? sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(lastUserPrompt))
            {
                AppendSystemMessage("Nothing to regenerate yet.");
                return;
            }

            inputBox.Text = lastUserPrompt;
            await BtnRunPromptAsync();
        }

        private void BtnStop_Click(object? sender, EventArgs e)
        {
            generationCts?.Cancel();
            AppendSystemMessage("Stop requested.");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                modelHost?.Dispose();
                modelHost = null;
            }

            base.Dispose(disposing);
        }

        private void SetBusyState(bool busy)
        {
            btnSend.Enabled = !busy;
            btnStop.Enabled = busy;
            btnStop.Visible = busy;
            btnCreateProject.Enabled = !busy;
            btnLoadWorkspace.Enabled = !busy;
            btnNewChat.Enabled = !busy;
            btnPromptEditor.Enabled = !busy;
        }

        private void TryRestoreLastWorkspace()
        {
            var folder = settings.LastWorkspaceFolder;
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            {
                return;
            }

            LoadWorkspace(folder);
        }

        private void ShowTypingIndicator(string text)
        {
            typingBaseText = text ?? string.Empty;
            typingTick = 0;

            if (string.IsNullOrWhiteSpace(typingBaseText))
            {
                typingTimer.Stop();
                typingLabel.Visible = false;
                typingLabel.Text = string.Empty;
                return;
            }

            typingLabel.Visible = true;
            typingLabel.Text = typingBaseText;
            typingTimer.Start();
        }

        private void AnimateTypingIndicator()
        {
            if (string.IsNullOrWhiteSpace(typingBaseText))
            {
                typingTimer.Stop();
                typingLabel.Visible = false;
                typingLabel.Text = string.Empty;
                return;
            }

            typingTick = (typingTick + 1) % 4;
            typingLabel.Text = typingBaseText + new string('.', typingTick);
        }

        private void AppendSystemMessage(string message)
        {
            AppendChatEntry("System", message, DateTime.Now, false, saveToHistory: true);
        }

        private void AppendChatEntry(string role, string message, DateTime timestamp, bool isUser, bool saveToHistory)
        {
            transcriptPanel.SuspendLayout();
            try
            {
                var bubble = new ChatMessageControl(role, timestamp, message, isUser, GetTranscriptWidth());
                transcriptPanel.Controls.Add(bubble);
                transcriptPanel.Controls.SetChildIndex(bubble, transcriptPanel.Controls.Count - 1);
                LayoutTranscriptMessages();
                bubble.UpdateAvailableWidth(GetTranscriptWidth());
                ScrollTranscriptToBottom(bubble);
            }
            finally
            {
                transcriptPanel.ResumeLayout();
            }

            if (saveToHistory)
            {
                AppendChatHistoryEntry(role, message, timestamp);
            }
        }

        private void ClearCurrentChatView()
        {
            transcriptPanel.Controls.Clear();
        }

        private void CopyCurrentChat()
        {
            if (string.IsNullOrWhiteSpace(currentChatHistoryFile) || !File.Exists(currentChatHistoryFile))
            {
                return;
            }

            try
            {
                Clipboard.SetText(File.ReadAllText(currentChatHistoryFile));
            }
            catch { }
        }

        private void PopulateModelSelector()
        {
            var modelsDir = ModelsDirectory;
            var available = ModelManager.GetModels()
                .Where(model => File.Exists(Path.Combine(modelsDir, model.FileName)))
                .ToList();

            modelComboBox.DataSource = available;
            modelComboBox.DisplayMember = nameof(ModelInfo.Name);
            modelComboBox.ValueMember = nameof(ModelInfo.FileName);

            if (modelComboBox.Items.Count > 0)
            {
                modelComboBox.SelectedIndex = 0;
            }
        }

        private string GetSelectedModelPath()
        {
            var selected = modelComboBox.SelectedItem as ModelInfo;
            if (selected == null)
            {
                return string.Empty;
            }

            return Path.Combine(ModelsDirectory, selected.FileName);
        }

        private void BtnPromptEditor_Click(object? sender, EventArgs e)
        {
            using var f = new PromptEditorForm(settings);
            f.ShowDialog(this);
            settings.SystemPrompt = SettingsManager.NormalizeSystemPrompt(settings.SystemPrompt);
            settings.Save();
        }

        private void BtnLoadWorkspace_Click(object? sender, EventArgs e)
        {
            using var dialog = new FolderBrowserDialog
            {
                Description = "Select the project workspace folder"
            };

            if (dialog.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath))
            {
                return;
            }

            LoadWorkspace(dialog.SelectedPath);
        }

        private void LoadWorkspace(string folder)
        {
            try
            {
                currentWorkspaceFolder = folder;
                currentProgressFile = Path.Combine(folder, ProgressFileName);
                currentWorkspaceStateFolder = Path.Combine(folder, WorkspaceStateDirectoryName);
                currentChatHistoryFolder = Path.Combine(currentWorkspaceStateFolder, ChatHistoryDirectoryName);
                workspaceLabel.Text = $"Workspace: {Path.GetFileName(folder)}";
                settings.LastWorkspaceFolder = folder;
                settings.Save();

                transcriptPanel.Controls.Clear();
                AppendSystemMessage($"Workspace loaded: {folder}");

                var summary = SummarizeWorkspace(folder);
                if (!string.IsNullOrWhiteSpace(summary))
                {
                    AppendSystemMessage(summary);
                }

                if (File.Exists(currentProgressFile))
                {
                    try
                    {
                        var progress = File.ReadAllText(currentProgressFile);
                        if (!string.IsNullOrWhiteSpace(progress))
                        {
                            AppendSystemMessage($"Progress notes:\n{progress}");
                        }
                    }
                    catch { }
                }
                else
                {
                    try
                    {
                        File.WriteAllText(currentProgressFile, $"# MCA Progress\n\n- Workspace loaded: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n");
                    }
                    catch { }
                }

                AppendWorkspaceProgress($"- Workspace loaded: {EscapeMarkdown(folder)}\n");
                LoadChatHistoryList();
            }
            finally
            {
            }
        }

        private void LoadChatHistoryList()
        {
            isChatHistoryLoading = true;
            try
            {
                var preserveFile = currentChatSession?.TranscriptPath ?? currentChatHistoryFile;
                chatHistoryListBox.Items.Clear();
                var fallbackWorkspace = !string.IsNullOrWhiteSpace(currentWorkspaceFolder)
                    ? currentWorkspaceFolder
                    : settings.LastWorkspaceFolder;
                var sessions = ChatHistoryCatalog.LoadAll(fallbackWorkspace);

                foreach (var session in sessions)
                {
                    chatHistoryListBox.Items.Add(new ChatHistoryCatalogItem(session));
                }

                if (!string.IsNullOrWhiteSpace(preserveFile))
                {
                    for (var i = 0; i < chatHistoryListBox.Items.Count; i++)
                    {
                        if (chatHistoryListBox.Items[i] is ChatHistoryCatalogItem item && string.Equals(item.Session.TranscriptPath, preserveFile, StringComparison.OrdinalIgnoreCase))
                        {
                            chatHistoryListBox.SelectedIndex = i;
                            break;
                        }
                    }
                }
            }
            finally
            {
                isChatHistoryLoading = false;
            }
        }

        private void StartNewChatHistory()
        {
            if (string.IsNullOrWhiteSpace(currentWorkspaceFolder))
            {
                return;
            }

            var title = $"Chat {DateTime.Now:yyyy-MM-dd HH:mm}";
            var session = ChatHistoryCatalog.CreateSession(title, currentWorkspaceFolder);
            currentChatSession = session;
            currentChatHistoryFile = session.TranscriptPath;
            currentChatHistoryFolder = Path.GetDirectoryName(session.TranscriptPath) ?? string.Empty;
            File.WriteAllText(session.TranscriptPath, $"# Chat {DateTime.Now:yyyy-MM-dd HH:mm:ss}\nTitle: {title}\nWorkspace: {currentWorkspaceFolder}\n\n");
            LoadChatHistoryList();
            SelectChatHistory(currentChatHistoryFile);
            LoadChatHistory(currentChatHistoryFile);
        }

        private void ChatHistoryListBox_SelectedIndexChanged(object? sender, EventArgs e)
        {
            if (isChatHistoryLoading)
            {
                return;
            }

            var selected = chatHistoryListBox.SelectedItem as ChatHistoryCatalogItem;
            if (selected == null || !File.Exists(selected.Session.TranscriptPath))
            {
                return;
            }

            if (currentChatSession != null && string.Equals(currentChatSession.TranscriptPath, selected.Session.TranscriptPath, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            SwitchToChatHistory(selected);
        }

        private void SwitchToChatHistory(ChatHistoryCatalogItem selected)
        {
            currentChatSession = selected.Session;
            currentChatHistoryFile = selected.Session.TranscriptPath;
            currentWorkspaceFolder = selected.Session.WorkspaceFolder;
            if (!string.IsNullOrWhiteSpace(currentWorkspaceFolder))
            {
                currentProgressFile = Path.Combine(currentWorkspaceFolder, ProgressFileName);
                currentWorkspaceStateFolder = Path.Combine(currentWorkspaceFolder, WorkspaceStateDirectoryName);
                currentChatHistoryFolder = Path.Combine(currentWorkspaceStateFolder, ChatHistoryDirectoryName);
                workspaceLabel.Text = $"Workspace: {Path.GetFileName(currentWorkspaceFolder)}";
                settings.LastWorkspaceFolder = currentWorkspaceFolder;
                settings.Save();
            }

            transcriptPanel.Controls.Clear();
            LoadChatHistory(currentChatHistoryFile);
            AppendWorkspaceProgressToTranscript();
            inputBox.Clear();
        }

        private void SelectChatHistory(string file)
        {
            if (!File.Exists(file))
            {
                return;
            }

            for (var i = 0; i < chatHistoryListBox.Items.Count; i++)
            {
                if (chatHistoryListBox.Items[i] is ChatHistoryCatalogItem item && string.Equals(item.Session.TranscriptPath, file, StringComparison.OrdinalIgnoreCase))
                {
                    if (chatHistoryListBox.SelectedIndex == i)
                    {
                        return;
                    }

                    chatHistoryListBox.SelectedIndex = i;
                    break;
                }
            }
        }

        private void LoadChatHistory(string file)
        {
            try
            {
                transcriptPanel.SuspendLayout();
                transcriptPanel.Controls.Clear();

                var entries = ChatHistoryCatalog.LoadTranscript(file);
                foreach (var entry in entries)
                {
                    AppendChatEntry(entry.Role, entry.Message, entry.Timestamp, string.Equals(entry.Role, "User", StringComparison.OrdinalIgnoreCase), saveToHistory: false);
                }

                LayoutTranscriptMessages();
                ScrollTranscriptToBottom();
            }
            catch
            {
                AppendSystemMessage($"Unable to load chat history: {file}");
            }
            finally
            {
                transcriptPanel.ResumeLayout();
            }
        }

        private void AppendChatHistoryEntry(string role, string message, DateTime timestamp)
        {
            if (currentChatSession == null || string.IsNullOrWhiteSpace(currentChatHistoryFile))
            {
                StartNewChatHistory();
            }

            if (currentChatSession == null || string.IsNullOrWhiteSpace(currentChatHistoryFile))
            {
                return;
            }

            try
            {
                ChatHistoryCatalog.AppendTranscriptEntry(currentChatSession, new MCA.Assistant.ChatTranscriptEntry
                {
                    Timestamp = timestamp,
                    Role = role,
                    Message = message
                });
            }
            catch { }
        }

        private string GetSystemPrompt()
        {
            return string.IsNullOrWhiteSpace(settings.SystemPrompt)
                ? SettingsManager.DefaultSystemPrompt
                : settings.SystemPrompt.Trim();
        }

        private string BuildModelPrompt(string systemPrompt, string userInput)
        {
            var promptParts = new List<string>
            {
                $"System: {systemPrompt}",
                string.Empty,
                "Tool Instructions:",
                "If the task requires workspace changes or file inspection, call a tool instead of refusing.",
                "When a tool is needed, output only a JSON object with keys tool and arguments.",
                toolRegistry.BuildToolReference(),
                string.Empty,
                "Workspace Context:",
                BuildWorkspaceContext(),
                string.Empty,
                "Conversation History:",
                BuildConversationHistoryContext(),
                string.Empty,
                $"User: {userInput}",
                "Assistant:"
            };

            return string.Join("\n", promptParts.Where(part => !string.IsNullOrWhiteSpace(part)));
        }

        private async Task<string> RunModelWithToolsAsync(LlamaHost host, string systemPrompt, string userInput, CancellationToken token)
        {
            var prompt = BuildModelPrompt(systemPrompt, userInput);
            var toolContext = new AssistantToolContext(currentWorkspaceFolder, currentChatHistoryFile);

            for (var step = 0; step < 5; step++)
            {
                var response = SanitizeModelResponse(await host.RunPromptAsync(prompt, 120, token));
                if (token.IsCancellationRequested)
                {
                    return response;
                }

                if (!AssistantToolRegistry.TryParseToolRequest(response, out var toolRequest) || toolRequest == null)
                {
                    return response;
                }

                if (!toolRegistry.TryExecute(toolRequest.Tool, toolContext, toolRequest.Arguments, out var toolResponse))
                {
                    return $"Tool error: {toolResponse.Message}";
                }

                AppendSystemMessage($"Tool {toolRequest.Tool}: {toolResponse.Message}");
                var toolResultJson = JsonSerializer.Serialize(new
                {
                    tool = toolRequest.Tool,
                    success = toolResponse.Success,
                    message = toolResponse.Message,
                    data = toolResponse.Data
                }, new JsonSerializerOptions { WriteIndented = true });

                prompt = BuildModelPrompt(systemPrompt, userInput) + "\n\nTool Result:\n" + toolResultJson + "\n\nContinue with the user's request using the tool result.";
            }

            return "Tool loop limit reached.";
        }

        private string BuildWorkspaceContext()
        {
            if (string.IsNullOrWhiteSpace(currentWorkspaceFolder) || !Directory.Exists(currentWorkspaceFolder))
            {
                return "No workspace loaded.";
            }

            var lines = new List<string>
            {
                $"Folder: {currentWorkspaceFolder}",
                SummarizeWorkspace(currentWorkspaceFolder)
            };

            var topFiles = Directory.GetFiles(currentWorkspaceFolder, "*", SearchOption.TopDirectoryOnly)
                .Select(Path.GetFileName)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Take(8)
                .ToList();

            if (topFiles.Count > 0)
            {
                lines.Add($"Files: {string.Join(", ", topFiles)}");
            }

            var progress = ReadWorkspaceProgress();
            if (!string.IsNullOrWhiteSpace(progress))
            {
                lines.Add("Progress:");
                lines.Add(progress);
            }

            return string.Join("\n", lines.Where(line => !string.IsNullOrWhiteSpace(line)));
        }

        private string BuildConversationHistoryContext()
        {
            if (string.IsNullOrWhiteSpace(currentChatHistoryFile) || !File.Exists(currentChatHistoryFile))
            {
                return "No prior conversation.";
            }

            var entries = ChatHistoryCatalog.LoadTranscript(currentChatHistoryFile)
                .Where(entry => !string.Equals(entry.Role, "System", StringComparison.OrdinalIgnoreCase))
                .TakeLast(8)
                .ToList();

            if (entries.Count == 0)
            {
                return "No prior conversation.";
            }

            return string.Join("\n", entries.Select(entry => $"{entry.Role}: {entry.Message}"));
        }

        private string ReadWorkspaceProgress()
        {
            if (string.IsNullOrWhiteSpace(currentProgressFile) || !File.Exists(currentProgressFile))
            {
                return string.Empty;
            }

            try
            {
                var lines = File.ReadAllLines(currentProgressFile)
                    .Where(line => !line.StartsWith("#", StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(line))
                    .TakeLast(8)
                    .ToList();
                return string.Join("\n", lines);
            }
            catch
            {
                return string.Empty;
            }
        }

        private void AppendWorkspaceProgressToTranscript()
        {
            var progress = ReadWorkspaceProgress();
            if (string.IsNullOrWhiteSpace(progress))
            {
                return;
            }

            AppendChatEntry("System", $"Previous workspace progress:\n{progress}", DateTime.Now, false, saveToHistory: false);
        }

        private int GetTranscriptWidth()
        {
            return Math.Max(320, transcriptPanel.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 24);
        }

        private void ScrollTranscriptToBottom(Control? target = null)
        {
            if (!transcriptPanel.IsHandleCreated)
            {
                return;
            }

            transcriptPanel.BeginInvoke(new Action(() =>
            {
                transcriptPanel.PerformLayout();
                if (target != null)
                {
                    transcriptPanel.ScrollControlIntoView(target);
                }

                transcriptPanel.AutoScrollPosition = new Point(0, int.MaxValue);
            }));
        }

        private void RefreshTranscriptBubbleWidths()
        {
            var width = GetTranscriptWidth();
            foreach (Control control in transcriptPanel.Controls)
            {
                if (control is ChatMessageControl bubble)
                {
                    bubble.UpdateAvailableWidth(width);
                }
            }

            LayoutTranscriptMessages();

            if (transcriptPanel.Controls.Count > 0)
            {
                ScrollTranscriptToBottom(transcriptPanel.Controls[transcriptPanel.Controls.Count - 1]);
            }
        }

        private void LayoutTranscriptMessages()
        {
            var width = GetTranscriptWidth();
            var y = transcriptPanel.Padding.Top;

            foreach (Control control in transcriptPanel.Controls)
            {
                if (control is not ChatMessageControl bubble)
                {
                    continue;
                }

                bubble.Dock = DockStyle.None;
                bubble.Width = width;
                bubble.UpdateAvailableWidth(width);
                bubble.Location = new Point(transcriptPanel.Padding.Left, y);
                y += bubble.Height + bubble.Margin.Vertical;
            }

            transcriptPanel.AutoScrollMinSize = new Size(0, y + transcriptPanel.Padding.Bottom);
        }

        

        private void BtnCreateProject_Click(object? sender, EventArgs e)
        {
            using var dialog = new FolderBrowserDialog
            {
                Description = "Select the workspace folder for the new project"
            };

            if (dialog.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(dialog.SelectedPath))
            {
                return;
            }

            LoadWorkspace(dialog.SelectedPath);
        }

        private string SummarizeWorkspace(string folder)
        {
            var files = Directory.Exists(folder)
                ? Directory.GetFiles(folder, "*", SearchOption.TopDirectoryOnly)
                : Array.Empty<string>();

            if (files.Length == 0)
            {
                return "Workspace is empty. Waiting for your commands.";
            }

            var readme = files.FirstOrDefault(file => string.Equals(Path.GetFileName(file), "README.md", StringComparison.OrdinalIgnoreCase));
            var sln = files.FirstOrDefault(file => Path.GetExtension(file).Equals(".sln", StringComparison.OrdinalIgnoreCase));
            var csproj = files.FirstOrDefault(file => Path.GetExtension(file).Equals(".csproj", StringComparison.OrdinalIgnoreCase));

            var parts = new List<string>
            {
                $"Workspace contains {files.Length} top-level file(s)."
            };

            if (sln != null)
            {
                parts.Add($"Solution: {Path.GetFileName(sln)}");
            }

            if (csproj != null)
            {
                parts.Add($"Project: {Path.GetFileName(csproj)}");
            }

            if (readme != null)
            {
                try
                {
                    var text = File.ReadAllText(readme);
                    var snippet = string.Join(Environment.NewLine, text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Take(10));
                    if (!string.IsNullOrWhiteSpace(snippet))
                    {
                        parts.Add($"README preview:\n{snippet}");
                    }
                }
                catch { }
            }

            return string.Join(Environment.NewLine, parts);
        }

        private bool TryHandleWorkspaceCommand(string input)
        {
            var prompt = input.Trim();
            var lower = prompt.ToLowerInvariant();
            if (TryHandleWorkspaceDelete(prompt, lower))
            {
                return true;
            }

            if (IsSolutionRequest(lower))
            {
                return HandleSolutionRequest(prompt);
            }

            if (!lower.Contains("create") || !lower.Contains("project"))
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(currentWorkspaceFolder))
            {
                AppendSystemMessage("Load a workspace first before creating a project.");
                return true;
            }

            var (template, name) = ParsePrompt(prompt);
            if (template == null || name == null)
            {
                AppendSystemMessage($"Unable to parse project request: {prompt}");
                return true;
            }

            var outputDir = Path.Combine(currentWorkspaceFolder, name);
            var cmd = $"new {template} -o \"{outputDir}\"";
            var ok = ProcessRunner.RunDotnetCommand(cmd, currentWorkspaceFolder, out var outText, out var errText);
            AppendSystemMessage(outText + "\n" + errText);
            AppendWorkspaceProgress($"- Created project '{EscapeMarkdown(name)}' with template '{EscapeMarkdown(template)}' in `{EscapeMarkdown(outputDir)}`\n");
            AppendChatHistoryEntry("System", $"Created project '{name}' using template '{template}' at {outputDir}", DateTime.Now);
            if (ok)
            {
                AppendSystemMessage($"Project '{name}' created at {outputDir}");
            }

            return true;
        }

        private bool TryHandleWorkspaceDelete(string prompt, string lowerPrompt)
        {
            if (!lowerPrompt.Contains("delete") && !lowerPrompt.Contains("remove"))
            {
                return false;
            }

            if (!(lowerPrompt.Contains("folder") || lowerPrompt.Contains("directory") || lowerPrompt.Contains("contents")))
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(currentWorkspaceFolder))
            {
                AppendSystemMessage("Load a workspace first before deleting folders or files.");
                return true;
            }

            var targetName = ParseWorkspaceDeleteTarget(prompt);
            if (string.IsNullOrWhiteSpace(targetName))
            {
                AppendSystemMessage($"Unable to parse delete request: {prompt}");
                return true;
            }

            var targetPath = Path.Combine(currentWorkspaceFolder, targetName);
            if (Directory.Exists(targetPath))
            {
                Directory.Delete(targetPath, true);
                AppendSystemMessage($"Deleted folder: {targetPath}");
                AppendWorkspaceProgress($"- Deleted folder `{EscapeMarkdown(targetPath)}`\n");
                AppendChatHistoryEntry("System", $"Deleted folder '{targetPath}'", DateTime.Now);
                return true;
            }

            if (File.Exists(targetPath))
            {
                File.Delete(targetPath);
                AppendSystemMessage($"Deleted file: {targetPath}");
                AppendWorkspaceProgress($"- Deleted file `{EscapeMarkdown(targetPath)}`\n");
                AppendChatHistoryEntry("System", $"Deleted file '{targetPath}'", DateTime.Now);
                return true;
            }

            AppendSystemMessage($"No folder or file named '{targetName}' was found in the workspace.");
            return true;
        }

        private static bool IsSolutionRequest(string lowerPrompt)
        {
            return (lowerPrompt.Contains("solution") || lowerPrompt.Contains(".sln") || lowerPrompt.Contains("sln"))
                && (lowerPrompt.Contains("create") || lowerPrompt.Contains("make") || lowerPrompt.Contains("add"));
        }

        private bool HandleSolutionRequest(string prompt)
        {
            if (string.IsNullOrWhiteSpace(currentWorkspaceFolder))
            {
                AppendSystemMessage("Load a workspace first before creating a solution file.");
                return true;
            }

            var existingSolution = Directory.GetFiles(currentWorkspaceFolder, "*.sln", SearchOption.TopDirectoryOnly).FirstOrDefault();
            var solutionName = Path.GetFileNameWithoutExtension(existingSolution ?? currentWorkspaceFolder);
            var solutionPath = existingSolution ?? Path.Combine(currentWorkspaceFolder, solutionName + ".sln");

            if (existingSolution == null)
            {
                var initCmd = $"new sln -n \"{solutionName}\"";
                var initOk = ProcessRunner.RunDotnetCommand(initCmd, currentWorkspaceFolder, out var initOut, out var initErr);
                AppendSystemMessage(initOut + "\n" + initErr);
                if (!initOk)
                {
                    AppendSystemMessage($"Unable to create solution file: {solutionName}.sln");
                    return true;
                }
            }

            var projectFiles = Directory.GetFiles(currentWorkspaceFolder, "*.csproj", SearchOption.AllDirectories).ToList();
            if (projectFiles.Count == 0)
            {
                AppendSystemMessage("Solution file is ready, but no project file was found to add.");
                AppendWorkspaceProgress($"- Created solution '{EscapeMarkdown(solutionPath)}' without project files\n");
                AppendChatHistoryEntry("System", $"Created solution '{solutionPath}' without project files", DateTime.Now);
                return true;
            }

            var addCmd = $"sln \"{solutionPath}\" add \"{projectFiles[0]}\"";
            var addOk = ProcessRunner.RunDotnetCommand(addCmd, currentWorkspaceFolder, out var addOut, out var addErr);
            AppendSystemMessage(addOut + "\n" + addErr);
            AppendWorkspaceProgress($"- Ensured solution '{EscapeMarkdown(solutionPath)}' includes `{EscapeMarkdown(projectFiles[0])}`\n");
            AppendChatHistoryEntry("System", $"Ensured solution '{solutionPath}' includes project '{projectFiles[0]}'", DateTime.Now);
            if (addOk)
            {
                AppendSystemMessage($"Solution updated: {solutionPath}");
            }

            return true;
        }

        private void AppendWorkspaceProgress(string entry)
        {
            if (string.IsNullOrWhiteSpace(currentProgressFile))
            {
                return;
            }

            try
            {
                File.AppendAllText(currentProgressFile, entry);
            }
            catch { }
        }

        private static string EscapeMarkdown(string text)
        {
            return text.Replace("`", "'");
        }

        private static string? ParseWorkspaceDeleteTarget(string prompt)
        {
            var patterns = new[]
            {
                @"(?:delete|remove)\s+(?:the\s+)?(?<name>.+?)\s+(?:folder|directory)",
                @"(?:delete|remove)\s+(?:the\s+)?(?:contents\s+of\s+)?(?<name>.+?)\s+from\s+the\s+workspace",
                @"(?:delete|remove)\s+(?:the\s+)?(?<name>.+?)\s+from\s+the\s+workspace"
            };

            foreach (var pattern in patterns)
            {
                var match = Regex.Match(prompt, pattern, RegexOptions.IgnoreCase);
                if (!match.Success)
                {
                    continue;
                }

                var name = match.Groups["name"].Value.Trim().Trim('"', '\'', '`');
                name = Regex.Replace(name, @"\s+and\s+all\s+of\s+its\s+contents.*$", string.Empty, RegexOptions.IgnoreCase).Trim();
                name = Regex.Replace(name, @"\s+and\s+contents.*$", string.Empty, RegexOptions.IgnoreCase).Trim();
                return string.IsNullOrWhiteSpace(name) ? null : name;
            }

            return null;
        }

        private LlamaHost? EnsureModelHost(string modelPath)
        {
            if (modelHost != null && string.Equals(loadedModelPath, modelPath, StringComparison.OrdinalIgnoreCase))
            {
                return modelHost;
            }

            modelHost?.Dispose();
            modelHost = new LlamaHost();
            if (!modelHost.LoadModel(modelPath))
            {
                loadedModelPath = null;
                return null;
            }

            loadedModelPath = modelPath;
            return modelHost;
        }

        private static string SanitizeModelResponse(string response)
        {
            if (string.IsNullOrWhiteSpace(response))
            {
                return string.Empty;
            }

            var text = response.Trim();
            text = Regex.Replace(text, @"^\s*(Assistant|AI|Model)\s*:\s*", string.Empty, RegexOptions.IgnoreCase);

            var stopMarkers = new[] { "\nUser:", "\nAssistant:", "\nSystem:", "User:", "Assistant:", "System:" };
            var cutIndex = -1;
            foreach (var marker in stopMarkers)
            {
                var idx = text.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (idx > 0 && (cutIndex < 0 || idx < cutIndex))
                {
                    cutIndex = idx;
                }
            }

            if (cutIndex > 0)
            {
                text = text.Substring(0, cutIndex).Trim();
            }

            return text;
        }

        private sealed class ThemedButton : Button
        {
            private bool isHovered;
            private bool isPressed;

            public ThemedButton()
            {
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                UpdateStyles();
            }

            protected override void OnMouseEnter(EventArgs e)
            {
                isHovered = true;
                Invalidate();
                base.OnMouseEnter(e);
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                isHovered = false;
                isPressed = false;
                Invalidate();
                base.OnMouseLeave(e);
            }

            protected override void OnMouseDown(MouseEventArgs mevent)
            {
                isPressed = true;
                Invalidate();
                base.OnMouseDown(mevent);
            }

            protected override void OnMouseUp(MouseEventArgs mevent)
            {
                isPressed = false;
                Invalidate();
                base.OnMouseUp(mevent);
            }

            protected override void OnEnabledChanged(EventArgs e)
            {
                Invalidate();
                base.OnEnabledChanged(e);
            }

            protected override void OnPaint(PaintEventArgs pevent)
            {
                pevent.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var bounds = ClientRectangle;
                if (bounds.Width <= 0 || bounds.Height <= 0)
                {
                    return;
                }

                var background = Enabled
                    ? (isPressed ? Color.FromArgb(72, 72, 80) : isHovered ? Color.FromArgb(62, 62, 70) : BackColor)
                    : Color.FromArgb(42, 42, 48);
                var border = Enabled ? Color.FromArgb(84, 84, 92) : Color.FromArgb(70, 70, 76);

                using var backgroundBrush = new SolidBrush(background);
                using var borderPen = new Pen(border);
                pevent.Graphics.FillRectangle(backgroundBrush, bounds);
                pevent.Graphics.DrawRectangle(borderPen, 0, 0, bounds.Width - 1, bounds.Height - 1);

                var textColor = Enabled ? ForeColor : Color.FromArgb(214, 214, 218);
                var textRect = Rectangle.Inflate(bounds, -Padding.Left, -Padding.Top);
                TextRenderer.DrawText(pevent.Graphics, Text, Font, textRect, textColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }

        private (string? template, string? name) ParsePrompt(string prompt)
        {
            var lower = prompt.ToLowerInvariant();
            string? template = null;
            if (lower.Contains("winforms")) template = "winforms";
            else if (lower.Contains("webapi") || lower.Contains("web api")) template = "webapi";
            else if (lower.Contains("console")) template = "console";
            else if (lower.Contains("classlib")) template = "classlib";

            string? name = null;
            var idx = lower.IndexOf("named ");
            if (idx >= 0)
            {
                name = prompt.Substring(idx + "named ".Length).Trim();
                name = name.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            }

            if (name == null)
            {
                name = prompt.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
            }

            if (template == null || name == null)
            {
                return (null, null);
            }

            foreach (var c in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(c, '_');
            }

            return (template, name);
        }

        private sealed class ChatHistoryItem
        {
            public ChatHistoryItem(string filePath)
            {
                FilePath = filePath;
                DisplayName = "Workspace Chat";
            }

            public string FilePath { get; }
            public string DisplayName { get; }

            public override string ToString() => DisplayName;
        }

        private sealed class ChatHistoryMetadata
        {
            public string WorkspaceFolder { get; set; } = string.Empty;
        }

        private ChatHistoryMetadata ReadChatHistoryMetadata(string file)
        {
            var metadata = new ChatHistoryMetadata { WorkspaceFolder = currentWorkspaceFolder };

            try
            {
                var lines = File.ReadLines(file).Take(12).ToList();
                foreach (var line in lines)
                {
                    if (line.StartsWith("Workspace:", StringComparison.OrdinalIgnoreCase))
                    {
                        metadata.WorkspaceFolder = line.Substring("Workspace:".Length).Trim();
                        break;
                    }
                }
            }
            catch { }

            return metadata;
        }

        private sealed class ChatTranscriptEntry
        {
            public DateTime Timestamp { get; set; }
            public string Role { get; set; } = string.Empty;
            public string Message { get; set; } = string.Empty;
        }

        private static class ChatHistoryStore
        {
            public static List<ChatTranscriptEntry> Load(string file)
            {
                var entries = new List<ChatTranscriptEntry>();
                if (!File.Exists(file))
                {
                    return entries;
                }

                var lines = File.ReadAllLines(file);
                var currentRole = string.Empty;
                var currentTimestamp = DateTime.Now;
                var currentMessage = new List<string>();
                foreach (var line in lines)
                {
                    if (TryParseHeader(line, out var timestamp, out var role))
                    {
                        if (!string.IsNullOrWhiteSpace(currentRole) || currentMessage.Count > 0)
                        {
                            entries.Add(new ChatTranscriptEntry
                            {
                                Timestamp = currentTimestamp,
                                Role = currentRole,
                                Message = string.Join(Environment.NewLine, currentMessage).TrimEnd()
                            });
                            currentMessage.Clear();
                        }

                        currentTimestamp = timestamp;
                        currentRole = role;
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(currentRole) && string.IsNullOrWhiteSpace(line))
                    {
                        continue;
                    }

                    currentMessage.Add(line);
                }

                if (!string.IsNullOrWhiteSpace(currentRole) || currentMessage.Count > 0)
                {
                    entries.Add(new ChatTranscriptEntry
                    {
                        Timestamp = currentTimestamp,
                        Role = currentRole,
                        Message = string.Join(Environment.NewLine, currentMessage).TrimEnd()
                    });
                }

                return entries.Where(entry => !string.IsNullOrWhiteSpace(entry.Role) || !string.IsNullOrWhiteSpace(entry.Message)).ToList();
            }

            public static void Save(string file, string workspaceFolder, IEnumerable<ChatTranscriptEntry> entries)
            {
                var orderedEntries = entries.OrderBy(entry => entry.Timestamp).ToList();
                var lines = new List<string>
                {
                    $"# Chat {DateTime.Now:yyyy-MM-dd HH:mm:ss}",
                    $"Workspace: {workspaceFolder}",
                    string.Empty
                };

                foreach (var entry in orderedEntries)
                {
                    lines.Add($"[{entry.Timestamp:yyyy-MM-dd HH:mm:ss}] {entry.Role}");
                    lines.Add(entry.Message);
                    lines.Add(string.Empty);
                }

                File.WriteAllLines(file, lines);
            }

            private static bool TryParseHeader(string line, out DateTime timestamp, out string role)
            {
                timestamp = DateTime.Now;
                role = string.Empty;
                if (!line.StartsWith("[", StringComparison.Ordinal) || !line.Contains("] "))
                {
                    return false;
                }

                var end = line.IndexOf(']');
                if (end <= 1)
                {
                    return false;
                }

                var stampText = line.Substring(1, end - 1);
                var roleText = line.Substring(end + 2).Trim();
                if (!DateTime.TryParse(stampText, out timestamp))
                {
                    timestamp = DateTime.Now;
                }

                role = roleText;
                return !string.IsNullOrWhiteSpace(role);
            }
        }
    }
}
