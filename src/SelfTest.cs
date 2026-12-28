using System;
using System.Collections.Generic;
using System.Data.SQLite;
using System.IO;

namespace StockApp
{
    static class SelfTest
    {
        static void Check(bool cond, string msg)
        {
            if (!cond) throw new Exception("FAIL: " + msg);
        }

        public static int Run()
        {
            string path = Path.Combine(Path.GetTempPath(), "stockapp_selftest_" + Guid.NewGuid().ToString("N") + ".db");
            try
            {
                var db = new Db(path);
                var p = new Product { Code = "A1", Name = "Yerba", Category = "Almacén", MinStock = 5 };
                db.SaveProduct(p);
                Check(p.Id > 0, "insert devuelve id");

                bool dup = false;
                try { db.SaveProduct(new Product { Code = "a1", Name = "Otra" }); }
                catch (InvalidOperationException) { dup = true; }
                Check(dup, "código duplicado rechazado (sin distinguir mayúsculas)");

                p.Name = "Yerba 1kg";
                db.SaveProduct(p);
                Check(db.ListProducts("1kg").Count == 1, "búsqueda encuentra por nombre");
                Check(db.ListProducts("almac").Count == 1, "búsqueda encuentra por categoría");

                var cats = db.ListCategories();
                Check(cats.Count == 1 && cats[0].Name == "Almacén" && cats[0].ProductCount == 1, "categoría creada automáticamente");

                bool dupCat = false;
                try { db.AddCategory("almacén"); }
                catch (InvalidOperationException) { dupCat = true; }
                Check(dupCat, "categoría duplicada rechazada (sin distinguir mayúsculas)");

                db.AddCategory("Bebidas");
                var p2 = new Product { Code = "BEB-1", Name = "Gaseosa", Category = "Bebidas", MinStock = 2 };
                db.SaveProduct(p2);
                Category almacen = null, bebidasCat = null;
                foreach (var cc in db.ListCategories())
                {
                    if (cc.Name == "Almacén") almacen = cc;
                    else if (cc.Name == "Bebidas") bebidasCat = cc;
                }
                Check(almacen != null && almacen.ProductCount == 1 && bebidasCat != null && bebidasCat.ProductCount == 1, "conteo de productos por categoría");

                db.RenameCategory(almacen.Id, almacen.Name, "Almacén general");
                Check(db.ListProducts("yerba")[0].Category == "Almacén general", "renombrar categoría actualiza productos");

                db.DeleteCategory(bebidasCat.Id, bebidasCat.Name);
                Check(db.ListProducts("gaseosa")[0].Category == "", "eliminar categoría deja productos sin categoría");
                Check(db.ListCategories().Count == 1 && db.ListCategories()[0].Name == "Almacén general", "solo queda una categoría");
                db.DeleteProduct(p2.Id);

                db.Move(p.Id, true, 10, "compra");
                var item = db.ListProducts("")[0];
                Check(item.Stock == 10, "entrada suma stock");
                Check(!item.IsLow, "stock 10 sobre mínimo 5 no es bajo");

                bool rejected = false;
                try { db.Move(p.Id, false, 11, "venta"); }
                catch (InvalidOperationException) { rejected = true; }
                Check(rejected, "salida mayor al stock rechazada");
                Check(db.ListProducts("")[0].Stock == 10, "stock intacto tras rechazo");

                db.Move(p.Id, false, 6, "venta");
                item = db.ListProducts("")[0];
                Check(item.Stock == 4, "salida resta stock");
                Check(item.IsLow, "stock bajo detectado");

                var movs = db.ListMovements(null, null, 10);
                Check(movs.Count == 2, "2 movimientos registrados");
                Check(movs[0].Qty == 6 && !movs[0].IsIn, "último movimiento = salida 6");
                Check(db.ListMovements(DateTime.Today, DateTime.Today, 10).Count == 2, "filtro por fecha incluye hoy");
                Check(db.ListMovements(DateTime.Today.AddDays(-3), DateTime.Today.AddDays(-1), 10).Count == 0, "filtro por fecha excluye otros días");

                bool sameFile = false;
                try { db.Backup(path); }
                catch (InvalidOperationException) { sameFile = true; }
                Check(sameFile, "backup sobre la base en uso rechazado");
                string bak = path + ".bak";
                db.Backup(bak);
                Check(File.Exists(bak), "backup genera archivo");
                Check(new Db(bak).ListProducts("").Count == 1, "backup es una base válida");

                db.DeleteProduct(p.Id);
                Check(db.ListProducts("").Count == 0, "producto eliminado");
                Check(db.ListMovements(null, null, 10).Count == 0, "movimientos eliminados en cascada");

                // reabrir la base para verificar persistencia del esquema
                var db2 = new Db(path);
                db2.SaveProduct(new Product { Code = "B2", Name = "Azúcar", MinStock = 1 });
                Check(db2.ListProducts("").Count == 1, "reabrir base conserva datos");

                RunMigrationAndSalesChecks();

                Console.WriteLine("SELFTEST OK");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("SELFTEST " + ex.Message);
                return 1;
            }
            finally
            {
                try { File.Delete(path); } catch { }
                try { File.Delete(path + ".bak"); } catch { }
            }
        }

        private static long Scalar(string path, string sql)
        {
            using (var c = new SQLiteConnection("Data Source=" + path + ";Version=3;Pooling=False;"))
            {
                c.Open();
                using (var cmd = new SQLiteCommand(sql, c)) return (long)cmd.ExecuteScalar();
            }
        }

        private static void RunMigrationAndSalesChecks()
        {
            string oldPath = Path.Combine(Path.GetTempPath(), "stockapp_selftest_old_" + Guid.NewGuid().ToString("N") + ".db");
            string salePath = Path.Combine(Path.GetTempPath(), "stockapp_selftest_sale_" + Guid.NewGuid().ToString("N") + ".db");
            try
            {
                using (var c = new SQLiteConnection("Data Source=" + oldPath + ";Version=3;Pooling=False;"))
                {
                    c.Open();
                    using (var cmd = new SQLiteCommand(
                        "CREATE TABLE products (id INTEGER PRIMARY KEY AUTOINCREMENT, code TEXT NOT NULL COLLATE NOCASE UNIQUE, name TEXT NOT NULL, category TEXT NOT NULL DEFAULT '', stock INTEGER NOT NULL DEFAULT 0 CHECK (stock >= 0), min_stock INTEGER NOT NULL DEFAULT 0 CHECK (min_stock >= 0));" +
                        "CREATE TABLE movements (id INTEGER PRIMARY KEY AUTOINCREMENT, product_id INTEGER NOT NULL REFERENCES products(id) ON DELETE CASCADE, date TEXT NOT NULL, kind TEXT NOT NULL CHECK (kind IN ('IN','OUT')), qty INTEGER NOT NULL CHECK (qty > 0), note TEXT NOT NULL DEFAULT '');" +
                        "CREATE TABLE categories (id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT NOT NULL COLLATE NOCASE UNIQUE);" +
                        "INSERT INTO products (code, name, stock) VALUES ('VIEJO', 'Producto viejo', 3);", c))
                        cmd.ExecuteNonQuery();
                }
                var oldDb = new Db(oldPath);
                var oldList = oldDb.ListProducts("");
                Check(oldList.Count == 1 && oldList[0].PriceCents == 0, "migración agrega price_cents en 0");
                oldList[0].PriceCents = 12345;
                oldDb.SaveProduct(oldList[0]);
                var reopened = new Db(oldPath);
                Check(reopened.ListProducts("")[0].PriceCents == 12345, "precio persiste tras reabrir y migrar");

                var sdb = new Db(salePath);
                var pa = new Product { Code = "S1", Name = "Alfajor", PriceCents = 1500 };
                var pb = new Product { Code = "S2", Name = "Agua", PriceCents = 900 };
                sdb.SaveProduct(pa);
                sdb.SaveProduct(pb);
                sdb.Move(pa.Id, true, 10, "carga");
                sdb.Move(pb.Id, true, 5, "carga");

                bool negPrice = false;
                try { sdb.SaveProduct(new Product { Code = "S3", Name = "Mal", PriceCents = -1 }); }
                catch (InvalidOperationException) { negPrice = true; }
                Check(negPrice, "precio negativo rechazado");

                bool emptyCart = false;
                try { sdb.Sell(new List<SaleLine>()); }
                catch (InvalidOperationException) { emptyCart = true; }
                Check(emptyCart, "carrito vacío rechazado");

                bool zeroQty = false;
                try { sdb.Sell(new List<SaleLine> { new SaleLine { ProductId = pa.Id, Qty = 0, PriceCents = 1500 } }); }
                catch (InvalidOperationException) { zeroQty = true; }
                Check(zeroQty, "cantidad <= 0 rechazada");

                bool missing = false;
                try { sdb.Sell(new List<SaleLine> { new SaleLine { ProductId = 999999, Qty = 1, PriceCents = 0 } }); }
                catch (InvalidOperationException) { missing = true; }
                Check(missing, "producto inexistente rechazado");

                bool wrongPrice = false;
                try { sdb.Sell(new List<SaleLine> { new SaleLine { ProductId = pa.Id, Qty = 1, PriceCents = 1600 } }); }
                catch (InvalidOperationException) { wrongPrice = true; }
                Check(wrongPrice, "precio distinto al de la base rechazado");

                bool mixedPrices = false;
                try
                {
                    sdb.Sell(new List<SaleLine>
                    {
                        new SaleLine { ProductId = pa.Id, Qty = 1, PriceCents = 1500 },
                        new SaleLine { ProductId = pa.Id, Qty = 1, PriceCents = 1400 }
                    });
                }
                catch (InvalidOperationException) { mixedPrices = true; }
                Check(mixedPrices, "mismo producto con precios distintos rechazado");

                long saleId = sdb.Sell(new List<SaleLine>
                {
                    new SaleLine { ProductId = pa.Id, Qty = 2, PriceCents = 1500 },
                    new SaleLine { ProductId = pb.Id, Qty = 1, PriceCents = 900 }
                });
                Check(saleId > 0, "venta devuelve id");
                Check(sdb.ListProducts("S1")[0].Stock == 8, "venta descuenta stock del primer ítem");
                Check(sdb.ListProducts("S2")[0].Stock == 4, "venta descuenta stock del segundo ítem");
                Check(Scalar(salePath, "SELECT COUNT(*) FROM sales") == 1, "1 venta registrada");
                Check(Scalar(salePath, "SELECT COUNT(*) FROM sale_items WHERE sale_id = " + saleId) == 2, "2 ítems de venta registrados");
                var ds = sdb.GetDaySummary(DateTime.Today);
                Check(ds.Count == 1 && ds.TotalCents == 3900, "resumen del día correcto");
                var other = sdb.GetDaySummary(DateTime.Today.AddDays(-1));
                Check(other.Count == 0 && other.TotalCents == 0, "resumen de otro día en 0");
                var allMovs = sdb.ListMovements(null, null, 100);
                Check(allMovs.Count == 4, "venta registra 2 movimientos");
                Check(!allMovs[0].IsIn && !allMovs[1].IsIn, "movimientos de venta son salidas");
                Check(allMovs[0].Note == "Venta #" + saleId && allMovs[1].Note == "Venta #" + saleId, "movimientos con nota Venta #id");

                bool soldOut = false;
                try
                {
                    sdb.Sell(new List<SaleLine>
                    {
                        new SaleLine { ProductId = pa.Id, Qty = 1, PriceCents = 1500 },
                        new SaleLine { ProductId = pb.Id, Qty = 100, PriceCents = 900 }
                    });
                }
                catch (InvalidOperationException) { soldOut = true; }
                Check(soldOut, "stock insuficiente rechazado");
                Check(sdb.ListProducts("S1")[0].Stock == 8 && sdb.ListProducts("S2")[0].Stock == 4, "atomicidad: stock intacto");
                Check(sdb.GetDaySummary(DateTime.Today).Count == 1 && sdb.GetDaySummary(DateTime.Today).TotalCents == 3900, "atomicidad: ventas intactas");
                Check(sdb.ListMovements(null, null, 100).Count == 4, "atomicidad: movimientos intactos");

                var pc = new Product { Code = "S3", Name = "Muestra", PriceCents = 0 };
                sdb.SaveProduct(pc);
                sdb.Move(pc.Id, true, 1, "carga");
                long zeroSale = sdb.Sell(new List<SaleLine> { new SaleLine { ProductId = pc.Id, Qty = 1, PriceCents = 0 } });
                Check(zeroSale > 0, "venta a $0 permitida");
                Check(sdb.GetDaySummary(DateTime.Today).Count == 2 && sdb.GetDaySummary(DateTime.Today).TotalCents == 3900, "venta a $0 no cambia total");

                sdb.DeleteProduct(pa.Id);
                Check(Scalar(salePath, "SELECT COUNT(*) FROM sale_items WHERE product_id IS NULL") == 1, "borrar producto vendido deja product_id NULL");
                Check(sdb.GetDaySummary(DateTime.Today).TotalCents == 3900, "borrar producto vendido conserva total");
            }
            finally
            {
                try { File.Delete(oldPath); } catch { }
                try { File.Delete(salePath); } catch { }
            }
        }
    }
}
