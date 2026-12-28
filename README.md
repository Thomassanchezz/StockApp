# StockApp

Control de stock para negocios en Windows 7 SP1, 8, 10 y 11.
C# WinForms sobre .NET Framework 4.8 + SQLite. Funciona sin instalación ni internet.

## Compilar

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Requiere solo Windows con .NET Framework 4.x (viene incluido). La primera vez descarga
`System.Data.SQLite` desde NuGet a `lib\`.

## Usar

Copiá la carpeta `dist\` completa a la PC y ejecutá `StockApp.exe`.

- **Productos**: alta/edición/baja, búsqueda, filtro "Solo stock bajo", orden por columna y resumen en la cabecera. El alta/edición incluye el **precio** del producto.
- **Entrada (+) / Salida (-)**: actualizan el stock y quedan registrados en la pestaña Movimientos.
- **Categorías**: pestaña para agregar, renombrar y eliminar categorías. En el alta/edición de producto se eligen de una lista desplegable (o se escribe una nueva y se crea sola).
- **Vender**: punto de venta mínimo. Buscá por código o nombre (o pasá el lector de código de barras y apretá Enter), agregá productos al carrito, ajustá cantidades con los botones "Cant. -" / "Cant. +" o quitalos con "Quitar". Ingresá el efectivo para ver el vuelto y confirmá la venta. Cada venta descuenta stock y queda registrada en Movimientos como "Venta #N"; arriba se muestra el resumen del día (cantidad de ventas y total).
- **Movimientos**: historial filtrable por rango de fechas (tildá las casillas Desde/Hasta).
- **Exportar CSV**: lista de productos (con precio) para abrir en Excel.
- **Copia de seguridad**: guarda una copia del archivo `.db` donde elijas.
- **Datos**: `%APPDATA%\StockApp\stock.db`.

## Autochequeo

```powershell
.\dist\StockApp.exe --selftest
```
