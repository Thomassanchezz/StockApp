using System.Windows.Forms;

namespace StockApp
{
    // DoubleBuffered es protected, por eso se expone con una subclase.
    public class BufferedGrid : DataGridView
    {
        public BufferedGrid()
        {
            DoubleBuffered = true;
        }
    }
}
