using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace StockApp
{
    public class MainForm : Form
    {
        private const int MovementLimit = 5000;

        private readonly Db _db;
        private readonly TextBox _search = new TextBox();
        private readonly CheckBox _onlyLow = new CheckBox();
        private readonly ToolStripStatusLabel _statusSummary = new ToolStripStatusLabel();
        private readonly ToolStripStatusLabel _statusDb = new ToolStripStatusLabel();
        private readonly BufferedGrid _grid = new BufferedGrid();
        private readonly BufferedGrid _movGrid = new BufferedGrid();
        private readonly Label _movCount = new Label();
        private readonly DateTimePicker _from = new DateTimePicker();
        private readonly DateTimePicker _to = new DateTimePicker();
        private readonly BufferedGrid _catGrid = new BufferedGrid();
        private readonly TextBox _catName = new TextBox();
        private readonly TabControl _tabs = new TabControl();
        private readonly Font _bold = new Font("Microsoft Sans Serif", 8.25f, FontStyle.Bold);

        public MainForm(Db db)
        {
            _db = db;
            Text = "Control de Stock";
            Font = new Font("Microsoft Sans Serif", 8.25f);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(960, 560);
            MinimumSize = new Size(720, 420);

            BuildUi();

            Load += delegate
            {
                _statusDb.Text = "Base: " + _db.FilePath;
                ReloadProducts();
                ReloadMovements();
                ReloadCategories();
            };
        }

        private void BuildUi()
        {
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(root);

            _tabs.Dock = DockStyle.Fill;
            var productsTab = new TabPage("Productos") { Padding = new Padding(6) };
            var movementsTab = new TabPage("Movimientos") { Padding = new Padding(6) };
            var categoriesTab = new TabPage("Categorías") { Padding = new Padding(6) };
            _tabs.TabPages.Add(productsTab);
            _tabs.TabPages.Add(movementsTab);
            _tabs.TabPages.Add(categoriesTab);
            root.Controls.Add(_tabs, 0, 0);
            _tabs.SelectedIndexChanged += delegate
            {
                if (_tabs.SelectedIndex == 1) ReloadMovements();
                else if (_tabs.SelectedIndex == 2) ReloadCategories();
            };

            var status = new StatusStrip { Dock = DockStyle.Fill, SizingGrip = false };
            _statusSummary.BorderSides = ToolStripStatusLabelBorderSides.Right;
            _statusSummary.BorderStyle = Border3DStyle.Etched;
            _statusDb.Spring = true;
            _statusDb.TextAlign = ContentAlignment.MiddleRight;
            status.Items.Add(_statusSummary);
            status.Items.Add(_statusDb);
            root.Controls.Add(status, 0, 1);

            BuildProductsTab(productsTab);
            BuildMovementsTab(movementsTab);
            BuildCategoriesTab(categoriesTab);
        }

        private void BuildProductsTab(TabPage tab)
        {
            var bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Padding = new Padding(0, 0, 0, 4)
            };

            bar.Controls.Add(new Label { Text = "Buscar:", AutoSize = true, Margin = new Padding(2, 7, 2, 0) });
            _search.Width = 170;
            _search.Margin = new Padding(0, 4, 8, 0);
            _search.TextChanged += delegate { ReloadProducts(); };
            bar.Controls.Add(_search);

            Button nuevo = MakeButton("Nuevo", 56);
            nuevo.Click += delegate { NewProduct(); };
            bar.Controls.Add(nuevo);

            Button editar = MakeButton("Editar", 56);
            editar.Click += delegate { if (RequireSelection()) EditSelected(); };
            bar.Controls.Add(editar);

            Button eliminar = MakeButton("Eliminar", 60);
            eliminar.Click += delegate { if (RequireSelection()) DeleteSelected(); };
            bar.Controls.Add(eliminar);

            Button entrada = MakeButton("Entrada (+)", 78);
            entrada.Click += delegate { if (RequireSelection()) MoveSelected(true); };
            bar.Controls.Add(entrada);

            Button salida = MakeButton("Salida (-)", 72);
            salida.Click += delegate { if (RequireSelection()) MoveSelected(false); };
            bar.Controls.Add(salida);

            Button csv = MakeButton("Exportar CSV", 86);
            csv.Click += delegate { ExportCsv(); };
            bar.Controls.Add(csv);

            Button backup = MakeButton("Copia de seguridad", 116);
            backup.Click += delegate { Backup(); };
            bar.Controls.Add(backup);

            _onlyLow.Text = "Solo stock bajo";
            _onlyLow.AutoSize = true;
            _onlyLow.Margin = new Padding(6, 6, 0, 0);
            _onlyLow.CheckedChanged += delegate { ReloadProducts(); };
            bar.Controls.Add(_onlyLow);

            StyleGrid(_grid);
            AddColumn(_grid, "Código", 13, null, true);
            AddColumn(_grid, "Producto", 34, null, true);
            AddColumn(_grid, "Categoría", 20, null, true);
            AddColumn(_grid, "Stock", 10, DataGridViewContentAlignment.MiddleRight, true);
            AddColumn(_grid, "Mínimo", 10, DataGridViewContentAlignment.MiddleRight, true);
            AddColumn(_grid, "Estado", 13, null, true);

            _grid.SortCompare += delegate(object s, DataGridViewSortCompareEventArgs e)
            {
                if (e.Column.Index == 3 || e.Column.Index == 4)
                {
                    long a = Convert.ToInt64(e.CellValue1 ?? 0L);
                    long b = Convert.ToInt64(e.CellValue2 ?? 0L);
                    e.SortResult = a.CompareTo(b);
                }
                else
                {
                    e.SortResult = string.Compare(Convert.ToString(e.CellValue1), Convert.ToString(e.CellValue2),
                        StringComparison.CurrentCultureIgnoreCase);
                }
                e.Handled = true;
            };
            _grid.CellFormatting += delegate(object s, DataGridViewCellFormattingEventArgs e)
            {
                if (e.RowIndex < 0 || e.ColumnIndex != 5) return;
                var p = _grid.Rows[e.RowIndex].Tag as Product;
                if (p == null) return;
                if (p.Stock <= 0)
                {
                    e.CellStyle.ForeColor = Color.Red;
                    e.CellStyle.Font = _bold;
                }
                else if (p.IsLow)
                {
                    e.CellStyle.ForeColor = Color.FromArgb(192, 0, 0);
                }
            };
            _grid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex >= 0) EditSelected();
            };

            tab.Controls.Add(MakeTabLayout(bar, _grid));
        }

        private void BuildMovementsTab(TabPage tab)
        {
            var bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Padding = new Padding(0, 0, 0, 4)
            };

            bar.Controls.Add(new Label { Text = "Desde:", AutoSize = true, Margin = new Padding(2, 7, 2, 0) });
            SetupDatePicker(_from);
            bar.Controls.Add(_from);
            bar.Controls.Add(new Label { Text = "Hasta:", AutoSize = true, Margin = new Padding(6, 7, 2, 0) });
            SetupDatePicker(_to);
            bar.Controls.Add(_to);

            _movCount.AutoSize = true;
            _movCount.ForeColor = SystemColors.GrayText;
            _movCount.Margin = new Padding(8, 7, 0, 0);
            bar.Controls.Add(_movCount);

            _from.ValueChanged += delegate { ReloadMovements(); };
            _to.ValueChanged += delegate { ReloadMovements(); };
            _from.CloseUp += delegate { ReloadMovements(); };
            _to.CloseUp += delegate { ReloadMovements(); };
            _from.MouseUp += delegate { ReloadMovements(); };
            _to.MouseUp += delegate { ReloadMovements(); };
            _from.KeyUp += delegate { ReloadMovements(); };
            _to.KeyUp += delegate { ReloadMovements(); };

            StyleGrid(_movGrid);
            AddColumn(_movGrid, "Fecha", 16, null, false);
            AddColumn(_movGrid, "Tipo", 9, null, false);
            AddColumn(_movGrid, "Código", 12, null, false);
            AddColumn(_movGrid, "Producto", 28, null, false);
            AddColumn(_movGrid, "Cantidad", 10, DataGridViewContentAlignment.MiddleRight, false);
            AddColumn(_movGrid, "Detalle", 25, null, false);
            _movGrid.CellFormatting += delegate(object s, DataGridViewCellFormattingEventArgs e)
            {
                if (e.RowIndex < 0 || e.ColumnIndex != 1) return;
                if ((e.Value as string) == "Salida") e.CellStyle.ForeColor = Color.FromArgb(192, 0, 0);
            };

            tab.Controls.Add(MakeTabLayout(bar, _movGrid));
        }

        private void BuildCategoriesTab(TabPage tab)
        {
            var bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Padding = new Padding(0, 0, 0, 4)
            };

            bar.Controls.Add(new Label { Text = "Nombre:", AutoSize = true, Margin = new Padding(2, 7, 2, 0) });
            _catName.Width = 200;
            _catName.Margin = new Padding(0, 4, 8, 0);
            bar.Controls.Add(_catName);

            Button add = MakeButton("Agregar", 75);
            add.Click += delegate { AddCategory(); };
            bar.Controls.Add(add);

            Button rename = MakeButton("Renombrar", 80);
            rename.Click += delegate { if (RequireCategorySelection()) RenameCategory(); };
            bar.Controls.Add(rename);

            Button del = MakeButton("Eliminar", 75);
            del.Click += delegate { if (RequireCategorySelection()) DeleteCategory(); };
            bar.Controls.Add(del);

            StyleGrid(_catGrid);
            AddColumn(_catGrid, "Categoría", 70, null, false);
            AddColumn(_catGrid, "Productos", 30, DataGridViewContentAlignment.MiddleRight, false);
            _catGrid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex >= 0) RenameCategory();
            };

            tab.Controls.Add(MakeTabLayout(bar, _catGrid));
        }

        private static TableLayoutPanel MakeTabLayout(Control bar, Control grid)
        {
            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(bar, 0, 0);
            layout.Controls.Add(grid, 0, 1);
            return layout;
        }

        private static Button MakeButton(string text, int width)
        {
            return new Button { Text = text, Width = width, Height = 25, Margin = new Padding(2, 2, 2, 2) };
        }

        private static void SetupDatePicker(DateTimePicker picker)
        {
            picker.Format = DateTimePickerFormat.Custom;
            picker.CustomFormat = "dd/MM/yyyy";
            picker.ShowCheckBox = true;
            picker.Checked = false;
            picker.Width = 100;
            picker.Margin = new Padding(0, 4, 4, 0);
        }

        private static void StyleGrid(DataGridView g)
        {
            g.Dock = DockStyle.Fill;
            g.ReadOnly = true;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.MultiSelect = false;
            g.RowHeadersVisible = false;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            g.BackgroundColor = SystemColors.Window;
            g.BorderStyle = BorderStyle.Fixed3D;
            g.CellBorderStyle = DataGridViewCellBorderStyle.Single;
            g.GridColor = SystemColors.Control;
            g.RowTemplate.Height = 21;
        }

        private static void AddColumn(DataGridView grid, string title, int weight, DataGridViewContentAlignment? align, bool sortable)
        {
            var col = new DataGridViewTextBoxColumn
            {
                HeaderText = title,
                FillWeight = weight,
                SortMode = sortable ? DataGridViewColumnSortMode.Automatic : DataGridViewColumnSortMode.NotSortable,
                ReadOnly = true
            };
            if (align.HasValue) col.DefaultCellStyle.Alignment = align.Value;
            grid.Columns.Add(col);
        }

        private Product SelectedProduct()
        {
            if (_grid.SelectedRows.Count == 0) return null;
            return _grid.SelectedRows[0].Tag as Product;
        }

        private bool RequireSelection()
        {
            if (SelectedProduct() != null) return true;
            MessageBox.Show(this, "Seleccioná un producto de la lista primero.", "Stock",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }

        private void ReloadProducts()
        {
            Product selected = SelectedProduct();
            long? keepId = selected != null ? (long?)selected.Id : null;

            var all = _db.ListProducts("");
            int lowCount = 0, zeroCount = 0;
            foreach (var p in all)
            {
                if (p.Stock <= 0) zeroCount++;
                else if (p.IsLow) lowCount++;
            }
            _statusSummary.Text = all.Count + " producto" + (all.Count == 1 ? "" : "s") +
                "  |  " + lowCount + " con stock bajo  |  " + zeroCount + " sin stock";

            string filter = _search.Text.Trim();
            bool onlyLow = _onlyLow.Checked;

            _grid.Rows.Clear();
            foreach (var p in all)
            {
                if (onlyLow && !p.IsLow) continue;
                if (filter.Length > 0 &&
                    p.Code.IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) < 0 &&
                    p.Name.IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) < 0 &&
                    p.Category.IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) < 0) continue;

                string state = p.Stock <= 0 ? "SIN STOCK" : (p.IsLow ? "STOCK BAJO" : "OK");
                int i = _grid.Rows.Add(p.Code, p.Name, p.Category, p.Stock, p.MinStock, state);
                _grid.Rows[i].Tag = p;
            }

            if (keepId.HasValue)
            {
                foreach (DataGridViewRow row in _grid.Rows)
                {
                    var p = row.Tag as Product;
                    if (p != null && p.Id == keepId.Value)
                    {
                        _grid.CurrentCell = row.Cells[0];
                        row.Selected = true;
                        break;
                    }
                }
            }
        }

        private void ReloadMovements()
        {
            DateTime? from = _from.Checked ? (DateTime?)_from.Value.Date : null;
            DateTime? to = _to.Checked ? (DateTime?)_to.Value.Date : null;
            var items = _db.ListMovements(from, to, MovementLimit);

            _movGrid.Rows.Clear();
            foreach (var m in items)
                _movGrid.Rows.Add(m.Date, m.IsIn ? "Entrada" : "Salida", m.Code, m.Name, m.Qty, m.Note);

            if (items.Count == 0) _movCount.Text = "Sin movimientos";
            else if (items.Count == MovementLimit) _movCount.Text = "Mostrando los últimos " + MovementLimit + " (filtrá por fecha para ver otros)";
            else _movCount.Text = items.Count + " movimiento" + (items.Count == 1 ? "" : "s");
        }

        private List<string> CategoryNames()
        {
            var names = new List<string>();
            foreach (var c in _db.ListCategories()) names.Add(c.Name);
            return names;
        }

        private void NewProduct()
        {
            using (var dlg = new ProductEditDialog(null, CategoryNames()))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try { _db.SaveProduct(dlg.Result); }
                catch (Exception ex) { Warn(ex.Message); return; }
                ReloadProducts();
                ReloadCategories();
            }
        }

        private void EditSelected()
        {
            Product p = SelectedProduct();
            if (p == null) return;
            var copy = new Product
            {
                Id = p.Id, Code = p.Code, Name = p.Name, Category = p.Category,
                Stock = p.Stock, MinStock = p.MinStock
            };
            using (var dlg = new ProductEditDialog(copy, CategoryNames()))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try { _db.SaveProduct(dlg.Result); }
                catch (Exception ex) { Warn(ex.Message); return; }
                ReloadProducts();
                ReloadCategories();
            }
        }

        private Category SelectedCategory()
        {
            if (_catGrid.SelectedRows.Count == 0) return null;
            return _catGrid.SelectedRows[0].Tag as Category;
        }

        private bool RequireCategorySelection()
        {
            if (SelectedCategory() != null) return true;
            MessageBox.Show(this, "Seleccioná una categoría de la lista primero.", "Stock",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return false;
        }

        private void ReloadCategories()
        {
            Category selected = SelectedCategory();
            long? keepId = selected != null ? (long?)selected.Id : null;

            _catGrid.Rows.Clear();
            foreach (var c in _db.ListCategories())
            {
                int i = _catGrid.Rows.Add(c.Name, c.ProductCount);
                _catGrid.Rows[i].Tag = c;
            }
            if (keepId.HasValue)
            {
                foreach (DataGridViewRow row in _catGrid.Rows)
                {
                    var c = row.Tag as Category;
                    if (c != null && c.Id == keepId.Value)
                    {
                        _catGrid.CurrentCell = row.Cells[0];
                        row.Selected = true;
                        break;
                    }
                }
            }
        }

        private void AddCategory()
        {
            try { _db.AddCategory(_catName.Text); }
            catch (Exception ex) { Warn(ex.Message); return; }
            _catName.Text = "";
            ReloadCategories();
        }

        private void RenameCategory()
        {
            Category c = SelectedCategory();
            if (c == null) return;
            using (var dlg = new TextPromptDialog("Renombrar categoría", "Nuevo nombre:", c.Name))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try { _db.RenameCategory(c.Id, c.Name, dlg.Value); }
                catch (Exception ex) { Warn(ex.Message); return; }
                ReloadCategories();
                ReloadProducts();
            }
        }

        private void DeleteCategory()
        {
            Category c = SelectedCategory();
            if (c == null) return;
            string msg = "¿Eliminar la categoría \"" + c.Name + "\"?";
            if (c.ProductCount > 0)
                msg += "\n\n" + c.ProductCount + " producto(s) quedarán sin categoría (no se borran).";
            var r = MessageBox.Show(this, msg, "Eliminar categoría", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (r != DialogResult.Yes) return;
            try { _db.DeleteCategory(c.Id, c.Name); }
            catch (Exception ex) { Warn(ex.Message); return; }
            ReloadCategories();
            ReloadProducts();
        }

        private void DeleteSelected()
        {
            Product p = SelectedProduct();
            if (p == null) return;
            var r = MessageBox.Show(this,
                "¿Eliminar \"" + p.Name + "\"?\n\nSe borrará también todo su historial de movimientos. Esta acción no se puede deshacer.",
                "Eliminar producto", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (r != DialogResult.Yes) return;
            try { _db.DeleteProduct(p.Id); }
            catch (Exception ex) { Warn(ex.Message); return; }
            ReloadProducts();
            ReloadMovements();
        }

        private void MoveSelected(bool isIn)
        {
            Product p = SelectedProduct();
            if (p == null) return;
            if (!isIn && p.Stock <= 0)
            {
                MessageBox.Show(this, "El producto no tiene stock disponible.", "Stock",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (var dlg = new MovementDialog(p, isIn))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try { _db.Move(p.Id, isIn, dlg.Qty, dlg.Note); }
                catch (Exception ex) { Warn(ex.Message); return; }
                ReloadProducts();
                ReloadMovements();
            }
        }

        private void ExportCsv()
        {
            using (var dlg = new SaveFileDialog())
            {
                dlg.Title = "Exportar productos a CSV";
                dlg.Filter = "CSV (*.csv)|*.csv";
                dlg.FileName = "productos-" + DateTime.Now.ToString("yyyy-MM-dd") + ".csv";
                dlg.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    var sb = new StringBuilder();
                    sb.AppendLine("Codigo;Nombre;Categoria;Stock;Stock minimo;Estado");
                    foreach (var p in _db.ListProducts(""))
                    {
                        string state = p.Stock <= 0 ? "SIN STOCK" : (p.IsLow ? "STOCK BAJO" : "OK");
                        sb.AppendLine(CsvField(p.Code) + ";" + CsvField(p.Name) + ";" + CsvField(p.Category) +
                            ";" + p.Stock + ";" + p.MinStock + ";" + state);
                    }
                    File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
                    MessageBox.Show(this, "Productos exportados a:\n" + dlg.FileName, "Stock",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex) { Warn("No se pudo exportar: " + ex.Message); }
            }
        }

        private static string CsvField(string value)
        {
            value = value ?? "";
            if (value.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0)
                return "\"" + value.Replace("\"", "\"\"") + "\"";
            return value;
        }

        private void Backup()
        {
            using (var dlg = new SaveFileDialog())
            {
                dlg.Title = "Guardar copia de seguridad";
                dlg.Filter = "Base de datos (*.db)|*.db";
                dlg.FileName = "stock-backup-" + DateTime.Now.ToString("yyyy-MM-dd-HHmm") + ".db";
                dlg.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    _db.Backup(dlg.FileName);
                    MessageBox.Show(this, "Copia de seguridad guardada en:\n" + dlg.FileName, "Stock",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex) { Warn("No se pudo guardar la copia: " + ex.Message); }
            }
        }

        private void Warn(string msg)
        {
            MessageBox.Show(this, msg, "Stock", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
