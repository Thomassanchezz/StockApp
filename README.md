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

- **Productos**: alta/edición/baja, búsqueda, filtro "Solo stock bajo", orden por columna y resumen en la cabecera.
- **Entrada (+) / Salida (-)**: actualizan el stock y quedan registrados en la pestaña Movimientos.
- **Categorías**: pestaña para agregar, renombrar y eliminar categorías. En el alta/edición de producto se eligen de una lista desplegable (o se escribe una nueva y se crea sola).
- **Movimientos**: historial filtrable por rango de fechas (tildá las casillas Desde/Hasta).
- **Exportar CSV**: lista de productos para abrir en Excel.
- **Copia de seguridad**: guarda una copia del archivo `.db` donde elijas.
- **Datos**: `%APPDATA%\StockApp\stock.db`.

## Autochequeo

```powershell
.\dist\StockApp.exe --selftest
```
