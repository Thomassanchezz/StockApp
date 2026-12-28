using System;
using System.Drawing;
using System.Windows.Forms;

namespace StockApp
{
    public class MovementDialog : Form
    {
        private readonly NumericUpDown _qty = new NumericUpDown();
        private readonly TextBox _note = new TextBox();

        public long Qty { get { return (long)_qty.Value; } }
        public string Note { get { return _note.Text.Trim(); } }

        public MovementDialog(Product p, bool isIn)
        {
            Text = isIn ? "Entrada de stock" : "Salida de stock";
            Font = new Font("Microsoft Sans Serif", 8.25f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(390, 190);

            Controls.Add(new Label
            {
                Text = p.Name + "   (stock actual: " + p.Stock + ")",
                Location = new Point(12, 12),
                AutoSize = true,
                Font = new Font(Font, FontStyle.Bold)
            });

            Controls.Add(new Label { Text = "Cantidad:", Location = new Point(12, 52), AutoSize = true });
            _qty.Location = new Point(96, 48);
            _qty.Width = 100;
            _qty.Minimum = 1;
            _qty.Maximum = isIn ? 1000000000 : Math.Max(1, p.Stock);
            _qty.Value = 1;
            _qty.ThousandsSeparator = true;
            Controls.Add(_qty);

            Controls.Add(new Label { Text = isIn ? "Detalle:" : "Motivo:", Location = new Point(12, 84), AutoSize = true });
            _note.Location = new Point(96, 80);
            _note.Width = 282;
            Controls.Add(_note);

            var ok = new Button
            {
                Text = isIn ? "Ingresar" : "Descontar", DialogResult = DialogResult.OK,
                Location = new Point(190, 150), Size = new Size(92, 25)
            };
            var cancel = new Button
            {
                Text = "Cancelar", DialogResult = DialogResult.Cancel,
                Location = new Point(288, 150), Size = new Size(80, 25)
            };
            AcceptButton = ok;
            CancelButton = cancel;
            Controls.Add(ok);
            Controls.Add(cancel);
        }
    }
}
