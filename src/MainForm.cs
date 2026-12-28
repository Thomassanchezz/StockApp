using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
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
        private readonly BufferedGrid _sellGrid = new BufferedGrid();
        private readonly TextBox _sellSearch = new TextBox();
        private readonly BufferedGrid _cartGrid = new BufferedGrid();
        private readonly List<Product> _sellProducts = new List<Product>();
        private readonly List<CartItem> _cart = new List<CartItem>();
        private readonly Label _sellTotal = new Label();
        private readonly Label _sellChange = new Label();
        private readonly Label _sellDay = new Label();
        private readonly Label _sellStatus = new Label();
        private readonly NumericUpDown _cash = new NumericUpDown();
        private readonly TabControl _tabs = new TabControl();
        private readonly Font _bold = new Font("Microsoft Sans Serif", 8.25f, FontStyle.Bold);

        private class CartItem
        {
            public long ProductId;
            public string Name;
            public long PriceCents;
            public long Qty;
            public long Stock;
        }

        public MainForm(Db db)
        {
            _db = db;
            Text = "Control de Stock";
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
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
            var sellTab = new TabPage("Vender") { Padding = new Padding(6) };
            _tabs.TabPages.Add(productsTab);
            _tabs.TabPages.Add(movementsTab);
            _tabs.TabPages.Add(categoriesTab);
            _tabs.TabPages.Add(sellTab);
            root.Controls.Add(_tabs, 0, 0);
            _tabs.SelectedIndexChanged += delegate
            {
                if (_tabs.SelectedIndex == 1) ReloadMovements();
                else if (_tabs.SelectedIndex == 2) ReloadCategories();
                else if (_tabs.SelectedIndex == 3) RefreshSellTab();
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
            BuildSellTab(sellTab);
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
            AddColumn(_grid, "Código", 12, null, true);
            AddColumn(_grid, "Producto", 30, null, true);
            AddColumn(_grid, "Categoría", 18, null, true);
            AddColumn(_grid, "Stock", 9, DataGridViewContentAlignment.MiddleRight, true);
            AddColumn(_grid, "Precio", 12, DataGridViewContentAlignment.MiddleRight, true);
            AddColumn(_grid, "Mínimo", 9, DataGridViewContentAlignment.MiddleRight, true);
            AddColumn(_grid, "Estado", 10, null, true);

            _grid.SortCompare += delegate(object s, DataGridViewSortCompareEventArgs e)
            {
                if (e.Column.Index == 4)
                {
                    var pa = _grid.Rows[e.RowIndex1].Tag as Product;
                    var pb = _grid.Rows[e.RowIndex2].Tag as Product;
                    long a = pa != null ? pa.PriceCents : 0;
                    long b = pb != null ? pb.PriceCents : 0;
                    e.SortResult = a.CompareTo(b);
                }
                else if (e.Column.Index == 3 || e.Column.Index == 5)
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
                if (e.RowIndex < 0 || e.ColumnIndex != 6) return;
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

        private void BuildSellTab(TabPage tab)
        {
            var bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Padding = new Padding(0, 0, 0, 4)
            };

            bar.Controls.Add(new Label { Text = "Buscar:", AutoSize = true, Margin = new Padding(2, 7, 2, 0) });
            _sellSearch.Width = 220;
            _sellSearch.Margin = new Padding(0, 4, 8, 0);
            bar.Controls.Add(_sellSearch);
            _sellSearch.TextChanged += delegate { RefreshSellGrid(); };
            _sellSearch.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                AddBySearch();
            };

            Button agregar = MakeButton("Agregar", 70);
            agregar.Click += delegate { AddSelectedToCart(); };
            bar.Controls.Add(agregar);

            StyleGrid(_sellGrid);
            AddColumn(_sellGrid, "Código", 20, null, false);
            AddColumn(_sellGrid, "Producto", 45, null, false);
            AddColumn(_sellGrid, "Precio", 18, DataGridViewContentAlignment.MiddleRight, false);
            AddColumn(_sellGrid, "Stock", 17, DataGridViewContentAlignment.MiddleRight, false);
            _sellGrid.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex >= 0) AddToCart(_sellGrid.Rows[e.RowIndex].Tag as Product);
            };

            var cartBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Padding = new Padding(0, 0, 0, 4)
            };
            Button minus = MakeButton("Cant. -", 62);
            minus.Click += delegate { ChangeCartQty(-1); };
            cartBar.Controls.Add(minus);
            Button plus = MakeButton("Cant. +", 62);
            plus.Click += delegate { ChangeCartQty(1); };
            cartBar.Controls.Add(plus);
            Button quitar = MakeButton("Quitar", 62);
            quitar.Click += delegate { RemoveCartSelected(); };
            cartBar.Controls.Add(quitar);

            StyleGrid(_cartGrid);
            AddColumn(_cartGrid, "Producto", 45, null, false);
            AddColumn(_cartGrid, "Precio", 19, DataGridViewContentAlignment.MiddleRight, false);
            AddColumn(_cartGrid, "Cantidad", 16, DataGridViewContentAlignment.MiddleRight, false);
            AddColumn(_cartGrid, "Subtotal", 20, DataGridViewContentAlignment.MiddleRight, false);

            var pay = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Padding = new Padding(0, 2, 0, 0)
            };
            _sellTotal.Text = "Total: $0,00";
            _sellTotal.AutoSize = true;
            _sellTotal.Font = _bold;
            _sellTotal.Margin = new Padding(2, 7, 10, 0);
            pay.Controls.Add(_sellTotal);

            pay.Controls.Add(new Label { Text = "Efectivo:", AutoSize = true, Margin = new Padding(2, 7, 2, 0) });
            _cash.Width = 90;
            _cash.DecimalPlaces = 2;
            _cash.Minimum = 0;
            _cash.Maximum = 99999999.99m;
            _cash.ThousandsSeparator = true;
            _cash.Margin = new Padding(0, 4, 8, 0);
            _cash.ValueChanged += delegate { UpdateChange(); };
            pay.Controls.Add(_cash);

            _sellChange.Text = "Vuelto: $0,00";
            _sellChange.AutoSize = true;
            _sellChange.Margin = new Padding(2, 7, 10, 0);
            pay.Controls.Add(_sellChange);

            Button confirm = MakeButton("Confirmar venta", 110);
            confirm.Click += delegate { ConfirmSale(); };
            pay.Controls.Add(confirm);

            _sellDay.Text = "Hoy: 0 ventas — $0,00";
            _sellDay.AutoSize = true;
            _sellDay.Margin = new Padding(10, 7, 0, 0);
            pay.Controls.Add(_sellDay);

            _sellStatus.AutoSize = true;
            _sellStatus.ForeColor = Color.ForestGreen;
            _sellStatus.Margin = new Padding(10, 7, 0, 0);
            pay.Controls.Add(_sellStatus);

            var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = new Padding(6, 0, 0, 0) };
            right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.Controls.Add(cartBar, 0, 0);
            right.Controls.Add(_cartGrid, 0, 1);
            right.Controls.Add(pay, 0, 2);

            var content = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            content.Controls.Add(_sellGrid, 0, 0);
            content.Controls.Add(right, 1, 0);

            tab.Controls.Add(MakeTabLayout(bar, content));
        }

        private static string Money(long cents)
        {
            return "$" + (cents / 100m).ToString("N2");
        }

        private void RefreshSellTab()
        {
            _sellStatus.Text = "";
            RefreshSellProducts();
            RenderCart();
            UpdateDaySummary();
        }

        private void RefreshSellProducts()
        {
            _sellProducts.Clear();
            _sellProducts.AddRange(_db.ListProducts(""));
            RefreshSellGrid();
        }

        private List<Product> FilteredSellProducts()
        {
            var list = new List<Product>();
            string filter = _sellSearch.Text.Trim();
            foreach (var p in _sellProducts)
            {
                if (filter.Length > 0 &&
                    p.Code.IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) < 0 &&
                    p.Name.IndexOf(filter, StringComparison.CurrentCultureIgnoreCase) < 0) continue;
                list.Add(p);
            }
            return list;
        }

        private void RefreshSellGrid()
        {
            _sellGrid.Rows.Clear();
            foreach (var p in FilteredSellProducts())
            {
                int i = _sellGrid.Rows.Add(p.Code, p.Name, Money(p.PriceCents), p.Stock);
                _sellGrid.Rows[i].Tag = p;
            }
        }

        private void AddSelectedToCart()
        {
            if (_sellGrid.SelectedRows.Count == 0) return;
            AddToCart(_sellGrid.SelectedRows[0].Tag as Product);
        }

        private void AddBySearch()
        {
            string q = _sellSearch.Text.Trim();
            if (q.Length == 0) return;
            Product found = null;
            foreach (var p in _sellProducts)
            {
                if (string.Equals(p.Code, q, StringComparison.CurrentCultureIgnoreCase)) { found = p; break; }
            }
            if (found == null)
            {
                var filtered = FilteredSellProducts();
                if (filtered.Count == 1) found = filtered[0];
            }
            if (found == null) return;
            if (!AddToCart(found)) return;
            _sellSearch.Text = "";
            _sellSearch.Focus();
        }

        private bool AddToCart(Product p)
        {
            if (p == null) return false;
            if (p.Stock <= 0)
            {
                MessageBox.Show(this, "Sin stock.", "Stock", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            CartItem item = null;
            foreach (var it in _cart)
            {
                if (it.ProductId == p.Id) { item = it; break; }
            }
            if (item != null)
            {
                if (item.Qty + 1 > p.Stock)
                {
                    MessageBox.Show(this, "Stock insuficiente para " + p.Name + " (disponible: " + p.Stock + ").", "Stock",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return false;
                }
                item.Qty++;
                item.Stock = p.Stock;
                item.PriceCents = p.PriceCents;
                item.Name = p.Name;
            }
            else
            {
                item = new CartItem
                {
                    ProductId = p.Id,
                    Name = p.Name,
                    PriceCents = p.PriceCents,
                    Qty = 1,
                    Stock = p.Stock
                };
                _cart.Add(item);
            }
            RenderCart();
            return true;
        }

        private CartItem SelectedCartItem()
        {
            if (_cartGrid.SelectedRows.Count == 0) return null;
            return _cartGrid.SelectedRows[0].Tag as CartItem;
        }

        private void ChangeCartQty(int delta)
        {
            CartItem it = SelectedCartItem();
            if (it == null) return;
            if (delta > 0 && it.Qty + 1 > it.Stock)
            {
                MessageBox.Show(this, "Stock insuficiente para " + it.Name + " (disponible: " + it.Stock + ").", "Stock",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            it.Qty += delta;
            if (it.Qty <= 0) _cart.Remove(it);
            RenderCart();
        }

        private void RemoveCartSelected()
        {
            CartItem it = SelectedCartItem();
            if (it == null) return;
            _cart.Remove(it);
            RenderCart();
        }

        private void RenderCart()
        {
            long? keepId = null;
            CartItem selected = SelectedCartItem();
            if (selected != null) keepId = selected.ProductId;

            _cartGrid.Rows.Clear();
            foreach (var it in _cart)
            {
                int i = _cartGrid.Rows.Add(it.Name, Money(it.PriceCents), it.Qty, Money(it.PriceCents * it.Qty));
                _cartGrid.Rows[i].Tag = it;
                if (keepId.HasValue && it.ProductId == keepId.Value)
                {
                    _cartGrid.CurrentCell = _cartGrid.Rows[i].Cells[0];
                    _cartGrid.Rows[i].Selected = true;
                }
            }
            UpdateTotals();
        }

        private long CartTotalCents()
        {
            long total = 0;
            foreach (var it in _cart) total = checked(total + it.PriceCents * it.Qty);
            return total;
        }

        private long CashCents()
        {
            return (long)Math.Round(_cash.Value * 100m, MidpointRounding.AwayFromZero);
        }

        private void UpdateTotals()
        {
            _sellTotal.Text = "Total: " + Money(CartTotalCents());
            UpdateChange();
        }

        private void UpdateChange()
        {
            long diff = CashCents() - CartTotalCents();
            _sellChange.Text = "Vuelto: " + (diff < 0 ? "—" : Money(diff));
        }

        private void UpdateDaySummary()
        {
            DaySummary s = _db.GetDaySummary(DateTime.Today);
            _sellDay.Text = "Hoy: " + s.Count + " venta" + (s.Count == 1 ? "" : "s") + " — " + Money(s.TotalCents);
        }

        private void ConfirmSale()
        {
            if (_cart.Count == 0)
            {
                MessageBox.Show(this, "El carrito está vacío.", "Stock", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            long total = CartTotalCents();
            if (CashCents() < total)
            {
                MessageBox.Show(this, "El efectivo no alcanza.", "Stock", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            bool hasZero = false;
            foreach (var it in _cart)
            {
                if (it.PriceCents == 0) { hasZero = true; break; }
            }
            if (hasZero)
            {
                var r = MessageBox.Show(this, "Hay productos con precio $0. ¿Confirmar la venta igual?", "Stock",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                if (r != DialogResult.Yes) return;
            }

            var lines = new List<SaleLine>();
            foreach (var it in _cart)
            {
                lines.Add(new SaleLine { ProductId = it.ProductId, Qty = it.Qty, PriceCents = it.PriceCents, Name = it.Name });
            }
            long saleId;
            try { saleId = _db.Sell(lines); }
            catch (Exception ex)
            {
                Warn(ex.Message);
                RefreshSellProducts();
                ReloadProducts();
                UpdateDaySummary();
                RefreshCartFromDb();
                return;
            }

            _sellSearch.Text = "";
            _cart.Clear();
            _cash.Value = 0;
            RenderCart();
            UpdateDaySummary();
            RefreshSellProducts();
            ReloadProducts();
            ReloadMovements();
            _sellStatus.Text = "Venta #" + saleId + " registrada.";
        }

        private void RefreshCartFromDb()
        {
            for (int i = _cart.Count - 1; i >= 0; i--)
            {
                CartItem it = _cart[i];
                Product found = null;
                foreach (var p in _sellProducts)
                {
                    if (p.Id == it.ProductId) { found = p; break; }
                }
                if (found == null) { _cart.RemoveAt(i); continue; }
                it.Name = found.Name;
                it.PriceCents = found.PriceCents;
                it.Stock = found.Stock;
                if (found.Stock <= 0) { _cart.RemoveAt(i); continue; }
                if (it.Qty > found.Stock) it.Qty = found.Stock;
            }
            RenderCart();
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
                int i = _grid.Rows.Add(p.Code, p.Name, p.Category, p.Stock, Money(p.PriceCents), p.MinStock, state);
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
                Stock = p.Stock, MinStock = p.MinStock, PriceCents = p.PriceCents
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
                    sb.AppendLine("Codigo;Nombre;Categoria;Precio;Stock;Stock minimo;Estado");
                    foreach (var p in _db.ListProducts(""))
                    {
                        string state = p.Stock <= 0 ? "SIN STOCK" : (p.IsLow ? "STOCK BAJO" : "OK");
                        sb.AppendLine(CsvField(p.Code) + ";" + CsvField(p.Name) + ";" + CsvField(p.Category) +
                            ";" + (p.PriceCents / 100m).ToString("0.00", CultureInfo.InvariantCulture) +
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
