using System;
using System.Windows.Forms;

namespace MCA.Assistant
{
    public class InputBox : Form
    {
        private TextBox textBox;
        private Button okBtn;
        private Button cancelBtn;
        public string Value => textBox.Text;

        public InputBox(string title, string prompt)
        {
            Text = title;
            Width = 600;
            Height = 150;
            StartPosition = FormStartPosition.CenterParent;
            var lbl = new Label { Left = 12, Top = 12, Width = 560, Text = prompt };
            textBox = new TextBox { Left = 12, Top = 36, Width = 560 };
            okBtn = new Button { Left = 340, Top = 68, Width = 112, Text = "OK" };
            cancelBtn = new Button { Left = 460, Top = 68, Width = 112, Text = "Cancel" };
            okBtn.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
            cancelBtn.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.AddRange(new Control[] { lbl, textBox, okBtn, cancelBtn });
        }
    }
}
