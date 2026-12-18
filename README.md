# CaloConverter

Aplicación de escritorio **portable para Windows** (C# / .NET 8 WPF + Magick.NET) dedicada exclusivamente a convertir lotes de imágenes de casi cualquier formato a **WebP**, con una interfaz minimalista en gama de gris y violeta.

## Descarga directa (Windows x64 Portable)

Descargá `CaloConverter.exe` desde la sección [**Releases**](../../releases/latest). No requiere instalación ni descargar .NET por separado.

## Funciones
- **Arrastrar y soltar** imágenes sueltas o carpetas completas (escaneo recursivo). También podés soltar archivos directo sobre `CaloConverter.exe`.
- **Soporte amplio de formatos**: JPG/JPEG, PNG, BMP, TIFF, GIF (incluyendo GIFs animados → WebP animado), ICO, AVIF, HEIC/HEIF, SVG, PSD, TGA, JP2, QOI y formatos RAW de cámara.
- **Procesamiento por lotes en paralelo** con seguimiento de progreso y ahorro de espacio por archivo y total.
- **Controles básicos integrados**:
  - Calidad WebP (`1–100%`) y modo **Sin pérdida (Lossless)**.
  - Carpeta de salida: misma carpeta del original o carpeta personalizada (con opción de conservar subcarpetas).
  - Redimensionado opcional proporcional (solo reduce si supera el máximo).
  - Quitar metadatos EXIF (conservando el perfil de color ICC), sobrescribir existentes y eliminar originales al confirmar la conversión.

## Compilar manualmente (Windows)

```powershell
dotnet test tests/CaloConverter.Tests/CaloConverter.Tests.csproj -c Release
dotnet publish src/CaloConverter/CaloConverter.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o publish
```
