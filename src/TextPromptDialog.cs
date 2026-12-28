using System;
using System.Drawing;
using System.Windows.Forms;

namespace StockApp
{
    public class TextPromptDialog : Form
    {
        private readonly TextBox _text = new TextBox();

        public string Value { get { return _text.Text.Trim(); } }

        public TextPromptDialog(string title, string label, string initial)
        {
            Text = title;
            Font = new Font("Microsoft Sans Serif", 8.25f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(360, 128);

            Controls.Add(new Label { Text = label, Location = new Point(12, 16), AutoSize = true });
            _text.Location = new Point(12, 38);
            _text.Width = 336;
            _text.Text = initial ?? "";
            Controls.Add(_text);

            var ok = new Button { Text = "Guardar", Location = new Point(176, 88), Size = new Size(80, 25) };
            var cancel = new Button
            {
                Text = "Cancelar", DialogResult = DialogResult.Cancel,
                Location = new Point(262, 88), Size = new Size(80, 25)
            };
            AcceptButton = ok;
            CancelButton = cancel;
            Controls.Add(ok);
            Controls.Add(cancel);

            ok.Click += delegate
            {
                if (Value.Length == 0)
                {
                    MessageBox.Show(this, "Ingresá un nombre.", "Stock", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                DialogResult = DialogResult.OK;
            };
        }
    }
}
