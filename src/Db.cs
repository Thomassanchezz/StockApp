using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;

namespace StockApp
{
    public class Product
    {
        public long Id;
        public string Code;
        public string Name;
        public string Category;
        public long Stock;
        public long MinStock;
        public long PriceCents;

        public bool IsLow { get { return Stock <= MinStock; } }
    }

    public class SaleLine
    {
        public long ProductId;
        public long Qty;
        public long PriceCents;
        public string Name;
    }

    public class DaySummary
    {
        public long Count;
        public long TotalCents;
    }

    public class Category
    {
        public long Id;
        public string Name;
        public long ProductCount;
    }

    public class Movement
    {
        public long Id;
        public string Date;
        public string Code;
        public string Name;
        public bool IsIn;
        public long Qty;
        public string Note;
    }

    public class Db
    {
        private readonly string _path;
        private readonly string _cs;

        public string FilePath { get { return _path; } }

        public Db(string path)
        {
            _path = path;
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            _cs = "Data Source=" + path + ";Version=3;Pooling=False;";
            using (var c = Open())
            {
                using (var cmd = new SQLiteCommand(
                    "CREATE TABLE IF NOT EXISTS products (" +
                    "  id INTEGER PRIMARY KEY AUTOINCREMENT," +
                    "  code TEXT NOT NULL COLLATE NOCASE UNIQUE," +
                    "  name TEXT NOT NULL," +
                    "  category TEXT NOT NULL DEFAULT ''," +
                    "  stock INTEGER NOT NULL DEFAULT 0 CHECK (stock >= 0)," +
                    "  min_stock INTEGER NOT NULL DEFAULT 0 CHECK (min_stock >= 0)," +
                    "  price_cents INTEGER NOT NULL DEFAULT 0 CHECK (price_cents >= 0));" +
                    "CREATE TABLE IF NOT EXISTS movements (" +
                    "  id INTEGER PRIMARY KEY AUTOINCREMENT," +
                    "  product_id INTEGER NOT NULL REFERENCES products(id) ON DELETE CASCADE," +
                    "  date TEXT NOT NULL," +
                    "  kind TEXT NOT NULL CHECK (kind IN ('IN','OUT'))," +
                    "  qty INTEGER NOT NULL CHECK (qty > 0)," +
                    "  note TEXT NOT NULL DEFAULT '');" +
                    "CREATE TABLE IF NOT EXISTS categories (" +
                    "  id INTEGER PRIMARY KEY AUTOINCREMENT," +
                    "  name TEXT NOT NULL COLLATE NOCASE UNIQUE);" +
                    "CREATE TABLE IF NOT EXISTS sales (" +
                    "  id INTEGER PRIMARY KEY AUTOINCREMENT," +
                    "  date TEXT NOT NULL," +
                    "  total_cents INTEGER NOT NULL CHECK (total_cents >= 0));" +
                    "CREATE TABLE IF NOT EXISTS sale_items (" +
                    "  id INTEGER PRIMARY KEY AUTOINCREMENT," +
                    "  sale_id INTEGER NOT NULL REFERENCES sales(id) ON DELETE CASCADE," +
                    "  product_id INTEGER REFERENCES products(id) ON DELETE SET NULL," +
                    "  product_name TEXT NOT NULL," +
                    "  unit_price_cents INTEGER NOT NULL CHECK (unit_price_cents >= 0)," +
                    "  qty INTEGER NOT NULL CHECK (qty > 0));" +
                    "CREATE INDEX IF NOT EXISTS idx_sales_date ON sales(date);" +
                    "CREATE INDEX IF NOT EXISTS idx_sale_items_sale_id ON sale_items(sale_id);" +
                    "CREATE INDEX IF NOT EXISTS idx_sale_items_product_id ON sale_items(product_id);" +
                    "INSERT OR IGNORE INTO categories (name) SELECT DISTINCT TRIM(category) FROM products WHERE TRIM(category) <> '';", c))
                {
                    cmd.ExecuteNonQuery();
                }
                EnsurePriceColumn(c);
            }
        }

        private static void EnsurePriceColumn(SQLiteConnection c)
        {
            bool exists = false;
            using (var cmd = new SQLiteCommand("PRAGMA table_info(products)", c))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    if (r.GetString(1) == "price_cents") { exists = true; break; }
                }
            }
            if (exists) return;
            using (var cmd = new SQLiteCommand(
                "ALTER TABLE products ADD COLUMN price_cents INTEGER NOT NULL DEFAULT 0 CHECK (price_cents >= 0);", c))
            {
                cmd.ExecuteNonQuery();
            }
        }

        private SQLiteConnection Open()
        {
            var c = new SQLiteConnection(_cs);
            c.Open();
            using (var cmd = new SQLiteCommand("PRAGMA foreign_keys = ON;", c)) cmd.ExecuteNonQuery();
            return c;
        }

        public List<Product> ListProducts(string filter)
        {
            var list = new List<Product>();
            using (var c = Open())
            using (var cmd = new SQLiteCommand(
                "SELECT id, code, name, category, stock, min_stock, price_cents FROM products " +
                "WHERE @f = '' OR code LIKE @like OR name LIKE @like OR category LIKE @like " +
                "ORDER BY name COLLATE NOCASE, code COLLATE NOCASE", c))
            {
                string f = (filter ?? "").Trim();
                cmd.Parameters.AddWithValue("@f", f);
                cmd.Parameters.AddWithValue("@like", "%" + f + "%");
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new Product
                        {
                            Id = r.GetInt64(0),
                            Code = r.GetString(1),
                            Name = r.GetString(2),
                            Category = r.GetString(3),
                            Stock = r.GetInt64(4),
                            MinStock = r.GetInt64(5),
                            PriceCents = r.GetInt64(6)
                        });
                    }
                }
            }
            return list;
        }

        public void SaveProduct(Product p)
        {
            p.Code = (p.Code ?? "").Trim();
            p.Name = (p.Name ?? "").Trim();
            p.Category = (p.Category ?? "").Trim();
            if (p.Code.Length == 0) throw new InvalidOperationException("Ingresá un código.");
            if (p.Name.Length == 0) throw new InvalidOperationException("Ingresá un nombre.");
            if (p.MinStock < 0) throw new InvalidOperationException("El stock mínimo no puede ser negativo.");
            if (p.PriceCents < 0) throw new InvalidOperationException("El precio no puede ser negativo.");

            try
            {
                using (var c = Open())
                {
                    string sql = p.Id == 0
                        ? "INSERT INTO products (code, name, category, min_stock, price_cents) VALUES (@code, @name, @category, @min, @price); SELECT last_insert_rowid();"
                        : "UPDATE products SET code = @code, name = @name, category = @category, min_stock = @min, price_cents = @price WHERE id = @id; SELECT @id;";
                    using (var cmd = new SQLiteCommand(sql, c))
                    {
                        cmd.Parameters.AddWithValue("@code", p.Code);
                        cmd.Parameters.AddWithValue("@name", p.Name);
                        cmd.Parameters.AddWithValue("@category", p.Category);
                        cmd.Parameters.AddWithValue("@min", p.MinStock);
                        cmd.Parameters.AddWithValue("@price", p.PriceCents);
                        cmd.Parameters.AddWithValue("@id", p.Id);
                        p.Id = (long)cmd.ExecuteScalar();
                    }
                    if (p.Category.Length > 0)
                    {
                        using (var cmd = new SQLiteCommand("INSERT OR IGNORE INTO categories (name) VALUES (@c)", c))
                        {
                            cmd.Parameters.AddWithValue("@c", p.Category);
                            cmd.ExecuteNonQuery();
                        }
                    }
                }
            }
            catch (SQLiteException ex)
            {
                if (ex.ResultCode == SQLiteErrorCode.Constraint)
                    throw new InvalidOperationException("Ya existe un producto con el código \"" + p.Code + "\".");
                throw;
            }
        }

        public List<Category> ListCategories()
        {
            var list = new List<Category>();
            using (var c = Open())
            using (var cmd = new SQLiteCommand(
                "SELECT c.id, c.name, COUNT(p.id) FROM categories c " +
                "LEFT JOIN products p ON p.category = c.name COLLATE NOCASE " +
                "GROUP BY c.id, c.name ORDER BY c.name COLLATE NOCASE", c))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    list.Add(new Category { Id = r.GetInt64(0), Name = r.GetString(1), ProductCount = r.GetInt64(2) });
                }
            }
            return list;
        }

        public void AddCategory(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) throw new InvalidOperationException("Ingresá un nombre de categoría.");
            try
            {
                using (var c = Open())
                using (var cmd = new SQLiteCommand("INSERT INTO categories (name) VALUES (@name)", c))
                {
                    cmd.Parameters.AddWithValue("@name", name);
                    cmd.ExecuteNonQuery();
                }
            }
            catch (SQLiteException ex)
            {
                if (ex.ResultCode == SQLiteErrorCode.Constraint)
                    throw new InvalidOperationException("Ya existe una categoría con ese nombre.");
                throw;
            }
        }

        public void RenameCategory(long id, string oldName, string newName)
        {
            newName = (newName ?? "").Trim();
            if (newName.Length == 0) throw new InvalidOperationException("Ingresá un nombre de categoría.");
            try
            {
                using (var c = Open())
                using (var tx = c.BeginTransaction())
                {
                    using (var cmd = new SQLiteCommand("UPDATE categories SET name = @new WHERE id = @id", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@new", newName);
                        cmd.Parameters.AddWithValue("@id", id);
                        cmd.ExecuteNonQuery();
                    }
                    using (var cmd = new SQLiteCommand("UPDATE products SET category = @new WHERE category = @old COLLATE NOCASE", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@new", newName);
                        cmd.Parameters.AddWithValue("@old", oldName);
                        cmd.ExecuteNonQuery();
                    }
                    tx.Commit();
                }
            }
            catch (SQLiteException ex)
            {
                if (ex.ResultCode == SQLiteErrorCode.Constraint)
                    throw new InvalidOperationException("Ya existe una categoría con ese nombre.");
                throw;
            }
        }

        public void DeleteCategory(long id, string name)
        {
            using (var c = Open())
            using (var tx = c.BeginTransaction())
            {
                using (var cmd = new SQLiteCommand("UPDATE products SET category = '' WHERE category = @name COLLATE NOCASE", c, tx))
                {
                    cmd.Parameters.AddWithValue("@name", name);
                    cmd.ExecuteNonQuery();
                }
                using (var cmd = new SQLiteCommand("DELETE FROM categories WHERE id = @id", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", id);
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
            }
        }

        public void DeleteProduct(long id)
        {
            using (var c = Open())
            using (var cmd = new SQLiteCommand("DELETE FROM products WHERE id = @id", c))
            {
                cmd.Parameters.AddWithValue("@id", id);
                cmd.ExecuteNonQuery();
            }
        }

        public void Backup(string destination)
        {
            if (string.Equals(Path.GetFullPath(destination), Path.GetFullPath(_path), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Elegí un archivo distinto al de la base en uso.");
            File.Copy(_path, destination, true);
        }

        public void Move(long productId, bool isIn, long qty, string note)
        {
            if (qty <= 0) throw new InvalidOperationException("La cantidad debe ser mayor a cero.");

            using (var c = Open())
            using (var tx = c.BeginTransaction())
            {
                using (var check = new SQLiteCommand("SELECT 1 FROM products WHERE id = @id", c, tx))
                {
                    check.Parameters.AddWithValue("@id", productId);
                    if (check.ExecuteScalar() == null)
                        throw new InvalidOperationException("El producto ya no existe.");
                }
                string update = isIn
                    ? "UPDATE products SET stock = stock + @q WHERE id = @id"
                    : "UPDATE products SET stock = stock - @q WHERE id = @id AND stock >= @q";
                using (var cmd = new SQLiteCommand(update, c, tx))
                {
                    cmd.Parameters.AddWithValue("@q", qty);
                    cmd.Parameters.AddWithValue("@id", productId);
                    if (cmd.ExecuteNonQuery() == 0)
                        throw new InvalidOperationException("Stock insuficiente para realizar la salida.");
                }
                using (var cmd = new SQLiteCommand(
                    "INSERT INTO movements (product_id, date, kind, qty, note) VALUES (@id, @date, @kind, @qty, @note)", c, tx))
                {
                    cmd.Parameters.AddWithValue("@id", productId);
                    cmd.Parameters.AddWithValue("@date", DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
                    cmd.Parameters.AddWithValue("@kind", isIn ? "IN" : "OUT");
                    cmd.Parameters.AddWithValue("@qty", qty);
                    cmd.Parameters.AddWithValue("@note", (note ?? "").Trim());
                    cmd.ExecuteNonQuery();
                }
                tx.Commit();
            }
        }

        public List<Movement> ListMovements(DateTime? from, DateTime? to, int limit)
        {
            var list = new List<Movement>();
            using (var c = Open())
            using (var cmd = new SQLiteCommand(
                "SELECT m.id, m.date, p.code, p.name, m.kind, m.qty, m.note " +
                "FROM movements m JOIN products p ON p.id = m.product_id " +
                "WHERE (@from = '' OR m.date >= @from) AND (@to = '' OR m.date <= @to) " +
                "ORDER BY m.id DESC LIMIT @limit", c))
            {
                cmd.Parameters.AddWithValue("@from", from.HasValue ? from.Value.ToString("yyyy-MM-dd 00:00") : "");
                cmd.Parameters.AddWithValue("@to", to.HasValue ? to.Value.ToString("yyyy-MM-dd 23:59") : "");
                cmd.Parameters.AddWithValue("@limit", limit);
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        list.Add(new Movement
                        {
                            Id = r.GetInt64(0),
                            Date = r.GetString(1),
                            Code = r.GetString(2),
                            Name = r.GetString(3),
                            IsIn = r.GetString(4) == "IN",
                            Qty = r.GetInt64(5),
                            Note = r.GetString(6)
                        });
                    }
                }
            }
            return list;
        }

        public long Sell(IList<SaleLine> lines)
        {
            if (lines == null || lines.Count == 0)
                throw new InvalidOperationException("El carrito está vacío.");

            var grouped = new List<SaleLine>();
            foreach (var line in lines)
            {
                if (line == null) throw new InvalidOperationException("El carrito está vacío.");
                if (line.Qty <= 0) throw new InvalidOperationException("La cantidad debe ser mayor a cero.");
                if (line.PriceCents < 0) throw new InvalidOperationException("El precio no puede ser negativo.");
                SaleLine found = null;
                foreach (var g in grouped)
                {
                    if (g.ProductId == line.ProductId) { found = g; break; }
                }
                if (found != null)
                {
                    if (found.PriceCents != line.PriceCents)
                        throw new InvalidOperationException("El carrito tiene precios distintos para un mismo producto.");
                    found.Qty = checked(found.Qty + line.Qty);
                }
                else
                {
                    grouped.Add(new SaleLine { ProductId = line.ProductId, Qty = line.Qty, PriceCents = line.PriceCents });
                }
            }

            using (var c = Open())
            using (var tx = c.BeginTransaction())
            {
                string date = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                long totalCents = 0;
                var resolved = new List<SaleLine>();
                foreach (var line in grouped)
                {
                    string name;
                    long stock, price;
                    using (var cmd = new SQLiteCommand("SELECT name, stock, price_cents FROM products WHERE id = @id", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@id", line.ProductId);
                        using (var r = cmd.ExecuteReader())
                        {
                            if (!r.Read()) throw new InvalidOperationException("Un producto del carrito ya no existe.");
                            name = r.GetString(0);
                            stock = r.GetInt64(1);
                            price = r.GetInt64(2);
                        }
                    }
                    if (stock < line.Qty)
                        throw new InvalidOperationException("Stock insuficiente para " + name + " (disponible: " + stock + ").");
                    if (price != line.PriceCents)
                        throw new InvalidOperationException("El precio de " + name + " cambió. Actualizá el carrito.");
                    totalCents = checked(totalCents + line.Qty * price);
                    resolved.Add(new SaleLine { ProductId = line.ProductId, Qty = line.Qty, PriceCents = price, Name = name });
                }

                long saleId;
                using (var cmd = new SQLiteCommand(
                    "INSERT INTO sales (date, total_cents) VALUES (@date, @total); SELECT last_insert_rowid();", c, tx))
                {
                    cmd.Parameters.AddWithValue("@date", date);
                    cmd.Parameters.AddWithValue("@total", totalCents);
                    saleId = (long)cmd.ExecuteScalar();
                }

                string note = "Venta #" + saleId;
                foreach (var line in resolved)
                {
                    using (var cmd = new SQLiteCommand(
                        "INSERT INTO sale_items (sale_id, product_id, product_name, unit_price_cents, qty) " +
                        "VALUES (@sale, @pid, @name, @price, @qty)", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@sale", saleId);
                        cmd.Parameters.AddWithValue("@pid", line.ProductId);
                        cmd.Parameters.AddWithValue("@name", line.Name);
                        cmd.Parameters.AddWithValue("@price", line.PriceCents);
                        cmd.Parameters.AddWithValue("@qty", line.Qty);
                        cmd.ExecuteNonQuery();
                    }
                    using (var cmd = new SQLiteCommand(
                        "UPDATE products SET stock = stock - @qty WHERE id = @id AND stock >= @qty", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@qty", line.Qty);
                        cmd.Parameters.AddWithValue("@id", line.ProductId);
                        if (cmd.ExecuteNonQuery() == 0)
                            throw new InvalidOperationException("Stock insuficiente para " + line.Name + ".");
                    }
                    using (var cmd = new SQLiteCommand(
                        "INSERT INTO movements (product_id, date, kind, qty, note) VALUES (@id, @date, 'OUT', @qty, @note)", c, tx))
                    {
                        cmd.Parameters.AddWithValue("@id", line.ProductId);
                        cmd.Parameters.AddWithValue("@date", date);
                        cmd.Parameters.AddWithValue("@qty", line.Qty);
                        cmd.Parameters.AddWithValue("@note", note);
                        cmd.ExecuteNonQuery();
                    }
                }
                tx.Commit();
                return saleId;
            }
        }

        public DaySummary GetDaySummary(DateTime day)
        {
            var summary = new DaySummary();
            using (var c = Open())
            using (var cmd = new SQLiteCommand(
                "SELECT COUNT(*), COALESCE(SUM(total_cents), 0) FROM sales WHERE date >= @from AND date <= @to", c))
            {
                cmd.Parameters.AddWithValue("@from", day.ToString("yyyy-MM-dd 00:00"));
                cmd.Parameters.AddWithValue("@to", day.ToString("yyyy-MM-dd 23:59"));
                using (var r = cmd.ExecuteReader())
                {
                    if (r.Read())
                    {
                        summary.Count = r.GetInt64(0);
                        summary.TotalCents = r.GetInt64(1);
                    }
                }
            }
            return summary;
        }
    }
}
