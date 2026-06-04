using System;
using System.IO;
using System.Windows.Forms;

namespace MCA.Assistant
{
    public class PromptEditorForm : Form
    {
        private readonly SettingsManager settings;
        private TextBox promptBox;
        private Button btnSave;
        private Button btnClose;

        public PromptEditorForm(SettingsManager settings)
        {
            this.settings = settings;
            Text = "System Prompt Editor";
            Width = 760;
            Height = 420;
            InitializeComponents();
            LoadPrompt();
        }

        private void InitializeComponents()
        {
            promptBox = new TextBox { Left = 12, Top = 12, Width = 720, Height = 320, Multiline = true, ScrollBars = ScrollBars.Both }; 
            btnSave = new Button { Left = 12, Top = 340, Width = 120, Text = "Save" };
            btnClose = new Button { Left = 620, Top = 340, Width = 112, Text = "Close" };
            Controls.AddRange(new Control[] { promptBox, btnSave, btnClose });
            btnSave.Click += BtnSave_Click;
            btnClose.Click += (s, e) => Close();
        }

        private void LoadPrompt()
        {
            promptBox.Text = string.IsNullOrWhiteSpace(settings.SystemPrompt)
                ? SettingsManager.DefaultSystemPrompt
                : settings.SystemPrompt;
        }

        private void BtnSave_Click(object? sender, EventArgs e)
        {
            settings.SystemPrompt = SettingsManager.NormalizeSystemPrompt(promptBox.Text);
            settings.Save();
            MessageBox.Show(this, "Saved.", "Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
