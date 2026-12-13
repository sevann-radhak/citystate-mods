# Citystate Metropolis: guía técnica corta + mod "Hello Sevann"

## 1. Datos técnicos (verificados en tu instalación)

- Motor: **Unity** (HDRP, DX12), runtime **Mono** (carpeta `MonoBleedingEdge`). No IL2CPP: por eso los mods C# funcionan.
- Doc oficial de modding: **dentro del juego**, en `C:\Program Files (x86)\Steam\steamapps\common\Citystate Metropolis\Modding\`
  - `README.md`, `Docs\CodeMods.md`, `Docs\Content.md`, `Docs\Workshop.md`, `CodeExample\` (mod "Pins").
- No necesitas Unity. No necesitas BepInEx. El juego tiene su propio cargador de mods.

### Tipos de mod
| Tipo | Formato | Cómo se hace |
|---|---|---|
| Contenido | FBX + PNG → `.csmpkg` | En el juego: Mods > Create |
| Mapa | PNG en escala de grises en `Heightmaps\` | Carpeta de mod |
| Traducción | `Loc\<Idioma>.json` | Carpeta de mod |
| Código | DLL C# (`netstandard2.1`, C# 9) + Harmony 2.2.2 | `dotnet build` |

### Dónde viven los mods
`%USERPROFILE%\AppData\LocalLow\Andy Sztark\Citystate Metropolis\Mods\<NombreMod>\`

- 1 subcarpeta = 1 mod.
- El juego crea `mod.json` (con un GUID) la primera vez. **Guárdalo**: es la identidad del mod.
- `disabled.txt` = mods desactivados.
- Mods del Workshop: en la carpeta de Steam. Salen en la misma lista.

### Cómo carga un mod de código
1. Al **arrancar** el juego, carga cada DLL de cada carpeta de mod (desde memoria).
2. Busca la **única** clase pública que hereda de `SGCodeMod` y la crea.
3. Llama a los métodos del ciclo de vida:
   - `OnLoad()`: 1 vez por arranque. Aquí van los parches Harmony.
   - `OnSceneReady()`: cada escena. Aquí va la UI.
   - `OnCityReady(bool loadedFromSave)`: la ciudad corre.
   - `OnSave` / `OnLoadData`: datos guardados con la ciudad.
4. Cambios en la DLL = efecto en el **siguiente arranque**.
5. Excepciones en estos métodos: el juego las captura y las muestra. Excepciones en parches Harmony: **no** se capturan.

### Herramientas de depuración
- Consola de mods: **F7** (o Mods > Installed > Console).
- Log: `%USERPROFILE%\AppData\LocalLow\Andy Sztark\Citystate Metropolis\Player.log`
- Si un mod rompe el arranque: Steam > Propiedades > Opciones de lanzamiento: `--no-code-mods` (sin mods de código) o `-nomods` (sin mods).

## 2. El mod "Hello Sevann"

Archivos (fuente): `HelloSevann/Mod.cs`, `HelloSevann/HelloSevann.csproj`.

Qué hace:
- `OnLoad`: escribe "Hello World, I'm Sevann" en el log.
- `OnCityReady`: muestra el mensaje junto al cursor (`SGModAPI.Notify`) y abre una ventana pequeña con el texto.

### Ya instalado
- DLL: `...\LocalLow\Andy Sztark\Citystate Metropolis\Mods\Hello Sevann\HelloSevann.dll`
- Backup de partidas: `...\LocalLow\Andy Sztark\Citystate Metropolis\Saves_backup_2026-12-13\`

### Compilar tú mismo (opcional)
Requiere .NET SDK 6+.
```
cd HelloSevann
dotnet build -c Release -p:Deploy=true
```
`Deploy=true` copia la DLL a la carpeta Mods.

## 3. Prueba (5 pasos)
1. Cierra el juego si está abierto. Ábrelo desde Steam.
2. Menú **Mods > Installed**: ves "Hello Sevann" con la marca "Contains code". Debe estar activo.
3. Carga una ciudad o crea una nueva.
4. Resultado esperado: mensaje "Hello World, I'm Sevann" junto al cursor + una ventana "Hello Sevann".
5. Pulsa **F7**: en la pestaña Log ves 2 líneas del mod (OnLoad y OnCityReady).

Si no sale nada: busca `Hello Sevann` o `HelloSevann` en `Player.log` y envíame esas líneas.

## Fuentes
- Doc oficial en la instalación: `Modding\README.md`, `Modding\Docs\CodeMods.md`, `Modding\CodeExample\`.
- Steam: https://store.steampowered.com/app/2828020
