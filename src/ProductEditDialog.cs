using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace StockApp
{
    public class ProductEditDialog : Form
    {
        private readonly TextBox _code = new TextBox();
        private readonly TextBox _name = new TextBox();
        private readonly ComboBox _category = new ComboBox();
        private readonly NumericUpDown _price = new NumericUpDown();
        private readonly NumericUpDown _minStock = new NumericUpDown();
        private readonly Product _existing;

        public Product Result { get; private set; }

        public ProductEditDialog(Product existing, IList<string> categories)
        {
            _existing = existing;
            _category.DropDownStyle = ComboBoxStyle.DropDown;
            _category.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            _category.AutoCompleteSource = AutoCompleteSource.ListItems;
            foreach (string c in categories) _category.Items.Add(c);

            Text = existing == null ? "Nuevo producto" : "Editar producto";
            Font = new Font("Microsoft Sans Serif", 8.25f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(390, 228);

            AddRow("Código:", _code, 12);
            AddRow("Nombre:", _name, 40);
            AddRow("Categoría:", _category, 68);
            AddRow("Precio:", _price, 96);
            _price.Width = 100;
            _price.DecimalPlaces = 2;
            _price.Minimum = 0;
            _price.Maximum = 9999999.99m;
            _price.ThousandsSeparator = true;
            AddRow("Stock mínimo:", _minStock, 124);
            _minStock.Width = 100;
            _minStock.Maximum = 1000000000;
            _minStock.ThousandsSeparator = true;

            var ok = new Button { Text = "Guardar", Location = new Point(202, 188), Size = new Size(80, 25) };
            var cancel = new Button { Text = "Cancelar", DialogResult = DialogResult.Cancel, Location = new Point(288, 188), Size = new Size(80, 25) };
            AcceptButton = ok;
            CancelButton = cancel;
            Controls.Add(ok);
            Controls.Add(cancel);

            ok.Click += delegate
            {
                string code = _code.Text.Trim();
                string name = _name.Text.Trim();
                if (code.Length == 0) { Warn("Ingresá un código."); return; }
                if (name.Length == 0) { Warn("Ingresá un nombre."); return; }
                Result = new Product
                {
                    Id = _existing != null ? _existing.Id : 0,
                    Code = code,
                    Name = name,
                    Category = _category.Text.Trim(),
                    Stock = _existing != null ? _existing.Stock : 0,
                    MinStock = (long)_minStock.Value,
                    PriceCents = (long)Math.Round(_price.Value * 100m, MidpointRounding.AwayFromZero)
                };
                DialogResult = DialogResult.OK;
            };

            if (existing != null)
            {
                _code.Text = existing.Code;
                _name.Text = existing.Name;
                _category.Text = existing.Category ?? "";
                _price.Value = Math.Min(existing.PriceCents / 100m, _price.Maximum);
                _minStock.Value = Math.Min(existing.MinStock, (long)_minStock.Maximum);
            }
        }

        private void AddRow(string label, Control input, int y)
        {
            Controls.Add(new Label { Text = label, Location = new Point(12, y + 4), AutoSize = true });
            input.Location = new Point(96, y);
            input.Width = 282;
            Controls.Add(input);
        }

        private void Warn(string msg)
        {
            MessageBox.Show(this, msg, "Stock", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
