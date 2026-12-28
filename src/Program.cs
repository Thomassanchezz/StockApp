using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace StockApp
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--selftest") return SelfTest.Run();

            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
            {
                MessageBox.Show("Ocurrió un error inesperado:\n" + e.Exception.Message, "Stock",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                var ex = e.ExceptionObject as Exception;
                MessageBox.Show("Ocurrió un error inesperado:\n" + (ex != null ? ex.Message : "Error desconocido"), "Stock",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            };

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string dbPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "StockApp", "stock.db");
            try
            {
                var db = new Db(dbPath);
                Application.Run(new MainForm(db));
                return 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show("No se pudo iniciar la aplicación:\n" + ex.Message, "Stock",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }
    }
}
