using System;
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
    }
}
